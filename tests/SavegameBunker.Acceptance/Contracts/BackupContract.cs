using System.Globalization;
using SavegameBunker.Acceptance.Driver;
using SavegameBunker.Acceptance.Layouts;
using SavegameBunker.Acceptance.World;

namespace SavegameBunker.Acceptance.Contracts;

/// <summary>
/// What a backup writes and what it tells the user: archive contents, verification, the warning for
/// paths that were left out, empty and unreadable save folders, how links are handled, and how a
/// game's archives are listed. Asserted through <see cref="IBackupDriver"/> only. Archive contents are
/// compared as sets of entry names at the archive root through <see cref="ArchiveInspector"/>, which
/// ignores a <c>.savegamebunker/</c> folder, so an engine that adds a manifest (OD12) holds the same
/// assertions. No test reads entry order, compression, archive size, or the number of a collision suffix.
/// Message wording is not part of the contract: a failure is a <see cref="BackupFailureCode"/> plus the
/// <see cref="BackupOutcome.Subject"/> the message names.
/// </summary>
public abstract class BackupContract : AcceptanceContract
{
    private const string GameId = "test-game";
    private const string DisplayName = "Test Game";

    // How many seconds ahead of now the collision row fills archive names (BHV-BACKUP-022).
    private const int CollisionWindowSeconds = 60;

    private static readonly BackupRequest Default = new();

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-001")]
    [Trait("Slice", "Backup")]
    public async Task Backup_writes_to_the_configured_folder_on_an_ordinary_fixed_volume()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithSaveFile(world);

        var outcome = await driver.BackupAsync(game.CatalogPath, GameId, Default, ct: TestContext.Current.CancellationToken);

        AssertWritten(outcome);
        var archive = Assert.Single(ArchiveInspector.ArchivesIn(game.ArchiveDir));
        AssertEntries(archive, "save.dat");
    }

    // The archive name is the timestamp the listing reads back. Written in the user's culture, a
    // non-Gregorian default calendar (th-TH: Buddhist, year + 543) put the backup centuries in the
    // future, so a save was reported "up to date" forever.
    [Theory]
    [InlineData("th-TH")]
    [InlineData("fa-IR")]
    [InlineData("ar-SA")]
    [Trait("Behavior", "BHV-BACKUP-002")]
    [Trait("Slice", "Backup")]
    public async Task Backup_names_the_archive_with_a_gregorian_timestamp_in_any_culture(string culture)
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithSaveFile(world);
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
        try
        {
            var before = DateTime.Now.AddSeconds(-1);
            var outcome = await driver.BackupAsync(game.CatalogPath, GameId, Default, ct: TestContext.Current.CancellationToken);
            var after = DateTime.Now.AddSeconds(1);

            AssertWritten(outcome);
            var archive = Assert.Single((await driver.ListArchivesAsync(game.CatalogPath, GameId)).Archives);
            Assert.InRange(archive.TakenAt, before, after);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-003")]
    [Trait("Slice", "Backup")]
    public async Task Backup_creates_the_destination_folder_when_it_does_not_exist_yet()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = NewGame(world, backupRoot: world.Root.Combine("not", "created", "yet"));
        world.WriteFile(Path.Combine("saves", GameId, "save.dat"), "payload");

        var outcome = await driver.BackupAsync(game.CatalogPath, GameId, Default, ct: TestContext.Current.CancellationToken);

        AssertWritten(outcome);
        Assert.True(Directory.Exists(game.ArchiveDir));
    }

    // Same volume, and in fact the same parent folder as the saves. A backup here survives everything
    // except losing the disk, which is the trade the user is entitled to make.
    [Fact]
    [Trait("Behavior", "BHV-BACKUP-004")]
    [Trait("Slice", "Backup")]
    public async Task Backup_accepts_a_destination_on_the_save_data_own_volume()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = NewGame(world, backupRoot: world.Root.Combine("beside-the-saves"));
        world.WriteFile(Path.Combine("saves", GameId, "save.dat"), "payload");

        var outcome = await driver.BackupAsync(game.CatalogPath, GameId, Default, ct: TestContext.Current.CancellationToken);

        AssertWritten(outcome);
        Assert.Single(ArchiveInspector.ArchivesIn(game.ArchiveDir));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-005")]
    [Trait("Slice", "Backup")]
    public async Task Backup_reports_a_missing_save_folder_rather_than_writing_an_empty_archive()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = NewGame(world, saveDirTemplate: world.Root.Combine("does-not-exist"));

        var outcome = await driver.BackupAsync(game.CatalogPath, GameId, Default, ct: TestContext.Current.CancellationToken);

        Assert.Equal(OutcomeKind.Failed, outcome.Kind);
        Assert.Equal(BackupFailureCode.SaveFolderMissing, outcome.Failure);
        Assert.False(Directory.Exists(game.ArchiveDir));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-006")]
    [Trait("Slice", "Backup")]
    public async Task Backup_reports_an_unresolvable_template_without_throwing()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = NewGame(world, saveDirTemplate: "%NOT_A_REAL_VARIABLE%/saves");

        var outcome = await driver.BackupAsync(game.CatalogPath, GameId, Default, ct: TestContext.Current.CancellationToken);

        Assert.Equal(OutcomeKind.Failed, outcome.Kind);
        Assert.Equal(BackupFailureCode.PathUnresolvable, outcome.Failure);
        Assert.Equal(DisplayName, outcome.Subject);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-007")]
    [Trait("Slice", "Backup")]
    public async Task Backup_writes_a_verified_archive_with_nested_files_and_leaves_no_tmp_behind()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = NewGame(world);
        world.WriteFile(Path.Combine("saves", GameId, "save.dat"), "payload");
        world.WriteFile(Path.Combine("saves", GameId, "nested", "inner.dat"), "nested-payload");

        var outcome = await driver.BackupAsync(game.CatalogPath, GameId, Default, ct: TestContext.Current.CancellationToken);

        AssertWritten(outcome);
        Assert.Empty(Directory.GetFiles(game.ArchiveDir, "*.zip.tmp"));
        var archive = Assert.Single(ArchiveInspector.ArchivesIn(game.ArchiveDir));
        AssertEntries(archive, "save.dat", "nested/inner.dat");
        Assert.Equal("payload".Length, ArchiveInspector.ReadEntryBytes(archive, "save.dat").Length);
        Assert.Equal("nested-payload".Length, ArchiveInspector.ReadEntryBytes(archive, "nested/inner.dat").Length);
    }

    // A locked file is skipped with a warning instead of aborting the whole backup: the archive
    // exists, and what was left out is named.
    [Fact]
    [Trait("Behavior", "BHV-BACKUP-008")]
    [Trait("Slice", "Backup")]
    public async Task Backup_of_a_locked_source_file_succeeds_without_it_and_names_the_skipped_path()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        if (Capabilities.FileLock(world.Root.Path) is { } why)
            Assert.Skip(why);
        var game = WithSaveFile(world);
        world.WriteFile(Path.Combine("saves", GameId, "other.dat"), "readable");

        BackupOutcome outcome;
        using (LayoutGenerator.LockedFile(Path.Combine(game.SaveDir, "save.dat")))
        {
            outcome = await driver.BackupAsync(game.CatalogPath, GameId, Default, ct: TestContext.Current.CancellationToken);
        }

        // Named as partial, so it never makes the game "up to date" or gets picked by bulk restore.
        Assert.Equal(OutcomeKind.Partial, outcome.Kind);
        Assert.Contains(outcome.SkippedPaths, path => path.Contains("save.dat", StringComparison.Ordinal));
        Assert.Equal(ArchiveNameKind.Partial, outcome.NameKind);
        Assert.Single(ArchiveInspector.ArchivesIn(game.ArchiveDir));
        var listed = Assert.Single((await driver.ListArchivesAsync(game.CatalogPath, GameId)).Archives);
        Assert.Equal(ArchiveNameKind.Partial, listed.NameKind);
        Assert.Empty(Directory.GetFiles(game.ArchiveDir, "*.zip.tmp"));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-009")]
    [Trait("Slice", "Backup")]
    public async Task A_backup_that_skipped_a_path_is_flagged_as_carrying_a_warning()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        if (Capabilities.FileLock(world.Root.Path) is { } why)
            Assert.Skip(why);
        var game = WithSaveFile(world);
        world.WriteFile(Path.Combine("saves", GameId, "other.dat"), "readable");

        BackupOutcome outcome;
        using (LayoutGenerator.LockedFile(Path.Combine(game.SaveDir, "save.dat")))
        {
            outcome = await driver.BackupAsync(game.CatalogPath, GameId, Default, ct: TestContext.Current.CancellationToken);
        }

        AssertWritten(outcome);
        Assert.Contains(outcome.Warnings, warning => warning.Kind == BackupWarningKind.SkippedPath);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-010")]
    [Trait("Slice", "Backup")]
    public async Task A_clean_backup_is_not_flagged_as_carrying_a_warning()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithSaveFile(world);

        var outcome = await driver.BackupAsync(game.CatalogPath, GameId, Default, ct: TestContext.Current.CancellationToken);

        Assert.Equal(OutcomeKind.Created, outcome.Kind);
        Assert.Empty(outcome.Warnings);
    }

    // Every file locked: an empty archive would become the newest backup and could be restored over
    // the real saves, so the backup fails and writes nothing.
    [Fact]
    [Trait("Behavior", "BHV-BACKUP-011")]
    [Trait("Slice", "Backup")]
    public async Task Backup_with_every_file_locked_fails_and_writes_no_archive()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        if (Capabilities.FileLock(world.Root.Path) is { } why)
            Assert.Skip(why);
        var game = WithSaveFile(world);

        BackupOutcome outcome;
        using (LayoutGenerator.LockedFile(Path.Combine(game.SaveDir, "save.dat")))
        {
            outcome = await driver.BackupAsync(game.CatalogPath, GameId, Default, ct: TestContext.Current.CancellationToken);
        }

        Assert.Equal(OutcomeKind.Failed, outcome.Kind);
        Assert.Equal(BackupFailureCode.AllFilesUnreadable, outcome.Failure);
        Assert.Contains(outcome.SkippedPaths, path => path.Contains("save.dat", StringComparison.Ordinal));
        Assert.Empty(Directory.Exists(game.ArchiveDir) ? Directory.GetFiles(game.ArchiveDir, "*.zip*") : []);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-012")]
    [Trait("Slice", "Backup")]
    public async Task Backup_of_a_save_file_with_non_ascii_characters_in_its_name_succeeds_and_verifies()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithSaveFile(world, fileName: "spielstand-übung-遊戲.dat");

        var outcome = await driver.BackupAsync(game.CatalogPath, GameId, Default, ct: TestContext.Current.CancellationToken);

        AssertWritten(outcome);
        var archive = Assert.Single(ArchiveInspector.ArchivesIn(game.ArchiveDir));
        AssertEntries(archive, "spielstand-übung-遊戲.dat");
    }

    // Two backups in quick succession may land in the same second. Either the second backup is
    // refused or it gets its own name; it never replaces the first. "Back up anyway" is requested so
    // the engine does not skip the second backup for unchanged saves (OD8), which keeps this test
    // decision-free.
    [Fact]
    [Trait("Behavior", "BHV-BACKUP-013")]
    [Trait("Slice", "Backup")]
    public async Task Two_consecutive_backups_of_the_same_game_never_lose_or_collide_on_the_first_archive()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithSaveFile(world);
        var anyway = new BackupRequest(AllowReuse: false);

        var first = await driver.BackupAsync(game.CatalogPath, GameId, anyway, ct: TestContext.Current.CancellationToken);
        AssertWritten(first);
        var firstArchive = Assert.Single(ArchiveInspector.ArchivesIn(game.ArchiveDir));

        var second = await driver.BackupAsync(game.CatalogPath, GameId, anyway, ct: TestContext.Current.CancellationToken);

        Assert.True(File.Exists(firstArchive), "the first backup's archive must survive a second backup");
        if (second.Kind is OutcomeKind.Created or OutcomeKind.Partial)
        {
            var secondArchive = ArchiveInspector.ArchivesIn(game.ArchiveDir).Single(a => a != firstArchive);
            Assert.NotEqual(firstArchive, secondArchive);
        }
        else
        {
            // A refusal is a failure that wrote no second archive, not a reused, empty or declined result.
            Assert.Equal(OutcomeKind.Failed, second.Kind);
            Assert.Equal(firstArchive, Assert.Single(ArchiveInspector.ArchivesIn(game.ArchiveDir)));
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-014")]
    [Trait("Slice", "Backup")]
    public async Task Backup_reports_an_empty_save_folder_and_writes_nothing()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = NewGame(world);

        var outcome = await driver.BackupAsync(game.CatalogPath, GameId, Default, ct: TestContext.Current.CancellationToken);

        Assert.Equal(OutcomeKind.Failed, outcome.Kind);
        Assert.Equal(BackupFailureCode.SaveFolderEmpty, outcome.Failure);
        Assert.Equal(game.SaveDir, outcome.Subject);
        Assert.False(Directory.Exists(game.ArchiveDir));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-015")]
    [Trait("Slice", "Backup")]
    public async Task A_tree_of_empty_subfolders_counts_as_empty()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = NewGame(world);
        LayoutGenerator.EmptySubfolders(game.SaveDir, Path.Combine("a", "b"));

        var outcome = await driver.BackupAsync(game.CatalogPath, GameId, Default, ct: TestContext.Current.CancellationToken);

        Assert.Equal(OutcomeKind.Failed, outcome.Kind);
        Assert.Equal(BackupFailureCode.SaveFolderEmpty, outcome.Failure);
        Assert.Equal(game.SaveDir, outcome.Subject);
        Assert.False(Directory.Exists(game.ArchiveDir));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-016")]
    [Trait("Slice", "Backup")]
    public async Task Backup_reports_a_save_folder_it_cannot_list_separately_from_an_empty_one()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        if (Capabilities.DenyAcl(world.Root.Path) is { } why)
            Assert.Skip(why);
        var game = WithSaveFile(world);
        LayoutGenerator.DenyRead(game.SaveDir);

        var outcome = await driver.BackupAsync(game.CatalogPath, GameId, Default, ct: TestContext.Current.CancellationToken);

        Assert.Equal(OutcomeKind.Failed, outcome.Kind);
        Assert.Equal(BackupFailureCode.SaveFolderUnreadable, outcome.Failure);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-017")]
    [Trait("Slice", "Backup")]
    public async Task Backup_reports_an_unavailable_backup_folder_and_writes_nothing()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithSaveFile(world);
        // A file, not a folder, occupies the path the engine needs for this game's archives.
        File.WriteAllText(game.ArchiveDir, "not a directory");

        var outcome = await driver.BackupAsync(game.CatalogPath, GameId, Default, ct: TestContext.Current.CancellationToken);

        Assert.Equal(OutcomeKind.Failed, outcome.Kind);
        Assert.Equal(BackupFailureCode.BackupRootUnavailable, outcome.Failure);
        Assert.Equal(game.BackupRoot, outcome.Subject);
        Assert.Empty(Directory.GetFiles(game.BackupRoot, "*.zip", SearchOption.AllDirectories));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-018")]
    [Trait("Slice", "Backup")]
    public async Task A_stale_temp_file_from_a_killed_run_is_removed_by_the_next_backup()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithSaveFile(world);
        Directory.CreateDirectory(game.ArchiveDir);
        // The shape both engines name a staging file in: a dot, 32 hex digits, ".zip.tmp".
        File.WriteAllText(Path.Combine(game.ArchiveDir, ".00000000000000000000000000000001.zip.tmp"), "leftover from a killed run");

        var outcome = await driver.BackupAsync(game.CatalogPath, GameId, Default, ct: TestContext.Current.CancellationToken);

        AssertWritten(outcome);
        Assert.Empty(Directory.GetFiles(game.ArchiveDir, "*.zip.tmp"));
        Assert.Single(ArchiveInspector.ArchivesIn(game.ArchiveDir));
    }

    // Links are never followed: whatever a junction in the save folder points at stays out of the archive.
    [Fact]
    [Trait("Behavior", "BHV-BACKUP-019")]
    [Trait("Slice", "Backup")]
    public async Task A_save_folder_containing_a_directory_junction_still_backs_up_successfully()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        if (Capabilities.Junction(world.Root.Path) is { } why)
            Assert.Skip(why);
        var game = WithSaveFile(world);
        world.WriteFile(Path.Combine("linked-target", "linked.dat"), "linked-payload");
        LayoutGenerator.Junction(world.Root, Path.Combine("saves", GameId, "junction"), world.Root.Combine("linked-target"));

        var outcome = await driver.BackupAsync(game.CatalogPath, GameId, Default, ct: TestContext.Current.CancellationToken);

        AssertWritten(outcome);
        var names = ArchiveInspector.EntryNames(Assert.Single(ArchiveInspector.ArchivesIn(game.ArchiveDir)));
        Assert.Contains("save.dat", names);
        Assert.DoesNotContain(names, name => name.Contains("linked.dat", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(names, name => name.StartsWith("junction/", StringComparison.OrdinalIgnoreCase));
    }

    // A symlinked file must not read as "has files" when the archive walk is about to skip it,
    // otherwise the backup would succeed with an empty archive instead of refusing like a genuinely
    // empty save folder.
    [Fact]
    [Trait("Behavior", "BHV-BACKUP-020")]
    [Trait("Slice", "Backup")]
    public async Task A_save_folder_containing_only_a_symlinked_file_is_refused_as_empty_not_backed_up_empty()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        if (Capabilities.Symlink(world.Root.Path) is { } why)
            Assert.Skip(why);
        var game = NewGame(world);
        var target = world.WriteFile("linked-target.dat", "linked-payload");
        LayoutGenerator.FileSymlink(world.Root, Path.Combine("saves", GameId, "save.dat"), target);

        var outcome = await driver.BackupAsync(game.CatalogPath, GameId, Default, ct: TestContext.Current.CancellationToken);

        Assert.Equal(OutcomeKind.Failed, outcome.Kind);
        // A refused backup may never create the game's folder at all, so "no archive" covers both.
        Assert.Empty(ArchiveInspector.ArchivesIn(game.ArchiveDir));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-021")]
    [Trait("Slice", "Backup")]
    public async Task Repeated_aborts_against_an_empty_save_folder_leave_the_backup_root_untouched()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = NewGame(world, backupRoot: world.Root.Combine("never-created-backups"));

        var first = await driver.BackupAsync(game.CatalogPath, GameId, Default, ct: TestContext.Current.CancellationToken);
        var second = await driver.BackupAsync(game.CatalogPath, GameId, Default, ct: TestContext.Current.CancellationToken);

        Assert.Equal(first.Failure, second.Failure);
        Assert.Equal(first.Subject, second.Subject);
        Assert.False(Directory.Exists(game.BackupRoot));
    }

    // The verified archive is never overwritten and never lost: when the name it is about to take is
    // already used, it is stored under another name. Both drivers read the real clock, so the test fills
    // the names of the next minute, one per second, and the backup collides whichever second it lands in
    // unless it takes a full minute, which no loaded test run does (two seconds was too narrow under load).
    [Fact]
    [Trait("Behavior", "BHV-BACKUP-022")]
    [Trait("Slice", "Backup")]
    public async Task Backup_survives_a_final_rename_collision_by_suffixing_the_archive()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithSaveFile(world);
        Directory.CreateDirectory(game.ArchiveDir);
        await driver.NextBackupMomentAsync();
        var now = DateTime.Now;
        var colliding = Enumerable.Range(0, CollisionWindowSeconds + 1)
            .Select(seconds => now.AddSeconds(seconds))
            .Select(moment => Path.Combine(game.ArchiveDir, moment.ToString("yyyy-MM-dd_HHmmss", CultureInfo.InvariantCulture) + ".zip"))
            .ToList();
        foreach (var path in colliding)
            File.WriteAllBytes(path, [9]);

        var outcome = await driver.BackupAsync(game.CatalogPath, GameId, new BackupRequest(AllowReuse: false), ct: TestContext.Current.CancellationToken);

        AssertWritten(outcome);
        var archives = ArchiveInspector.ArchivesIn(game.ArchiveDir);
        Assert.Equal(colliding.Count + 1, archives.Count);
        var added = Assert.Single(archives.Except(colliding, StringComparer.OrdinalIgnoreCase));
        AssertSamePath(added, outcome.ArchivePath);
        // The archive took another name: a backup slow enough to land after every filled second would
        // take the plain name and never meet a collision, which must not read as a pass.
        Assert.DoesNotMatch(@"^\d{4}-\d{2}-\d{2}_\d{6}\.zip$", Path.GetFileName(added));
        Assert.Empty(Directory.GetFiles(game.ArchiveDir, "*.zip.tmp"));
        foreach (var path in colliding)
            Assert.Equal(new byte[] { 9 }, File.ReadAllBytes(path));
    }

    // A timestamp taken before the write would let a long-running backup produce an archive whose own
    // name predates a save file written while it ran, reading as "changed since backup" on a backup
    // that just succeeded. The name is taken when the write has finished.
    [Fact]
    [Trait("Behavior", "BHV-BACKUP-023")]
    [Trait("Slice", "Backup")]
    public async Task Archive_timestamp_is_taken_after_writing_and_verifying_not_before()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithSaveFile(world);

        var beforeBackupCall = DateTime.Now;
        var outcome = await driver.BackupAsync(game.CatalogPath, GameId, Default, ct: TestContext.Current.CancellationToken);
        AssertWritten(outcome);
        var afterBackupCall = DateTime.Now;

        var archive = Assert.Single((await driver.ListArchivesAsync(game.CatalogPath, GameId)).Archives);

        // Second-precision file name against sub-second DateTime.Now: allow the one second the name's
        // own format truncates.
        Assert.True(archive.TakenAt >= beforeBackupCall.AddSeconds(-1),
            $"TakenAt {archive.TakenAt:O} is more than a second before the call started ({beforeBackupCall:O}).");
        Assert.True(archive.TakenAt <= afterBackupCall.AddSeconds(1),
            $"TakenAt {archive.TakenAt:O} is more than a second after the call returned ({afterBackupCall:O}).");
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-024")]
    [Trait("Slice", "Backup")]
    public async Task ListBackups_returns_archives_newest_first()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = NewGame(world);
        SeedArchiveFile(game, "2026-07-20_100000.zip");
        SeedArchiveFile(game, "2026-07-25_143012.zip");
        SeedArchiveFile(game, "2026-07-22_090000.zip");

        var listing = await driver.ListArchivesAsync(game.CatalogPath, GameId);

        Assert.Equal(
            ["2026-07-25_143012.zip", "2026-07-22_090000.zip", "2026-07-20_100000.zip"],
            listing.Archives.Select(a => Path.GetFileName(a.FilePath)));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-025")]
    [Trait("Slice", "Backup")]
    public async Task ListBackups_ignores_temp_files()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = NewGame(world);
        SeedArchiveFile(game, "2026-07-25_143012.zip");
        SeedArchiveFile(game, "2026-07-25_143013.zip.tmp");

        var listing = await driver.ListArchivesAsync(game.CatalogPath, GameId);

        var archive = Assert.Single(listing.Archives);
        Assert.False(archive.FilePath.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-026")]
    [Trait("Slice", "Backup")]
    public async Task ListBackups_parses_the_timestamp_out_of_the_file_name()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = NewGame(world);
        SeedArchiveFile(game, "2026-07-25_143012.zip");

        var listing = await driver.ListArchivesAsync(game.CatalogPath, GameId);

        var archive = Assert.Single(listing.Archives);
        Assert.Equal(new DateTime(2026, 7, 25, 14, 30, 12), archive.TakenAt);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-027")]
    [Trait("Slice", "Backup")]
    public async Task ListBackups_falls_back_to_the_write_time_for_a_name_it_cannot_parse()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = NewGame(world);
        var path = SeedArchiveFile(game, "hand-renamed.zip");

        var listing = await driver.ListArchivesAsync(game.CatalogPath, GameId);

        var archive = Assert.Single(listing.Archives);
        Assert.Equal(File.GetLastWriteTime(path), archive.TakenAt);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-028")]
    [Trait("Slice", "Backup")]
    public async Task ListBackups_reports_the_archive_size_on_disk()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = NewGame(world);
        var path = SeedArchiveFile(game, "2026-07-25_143012.zip", new byte[12345]);

        var listing = await driver.ListArchivesAsync(game.CatalogPath, GameId);

        var archive = Assert.Single(listing.Archives);
        Assert.Equal(new FileInfo(path).Length, archive.SizeBytes);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-029")]
    [Trait("Slice", "Backup")]
    public async Task ListBackups_returns_empty_for_an_unreachable_backup_root()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = NewGame(world, backupRoot: world.Root.Combine("never-created"));

        var listing = await driver.ListArchivesAsync(game.CatalogPath, GameId);

        Assert.Empty(listing.Archives);
        Assert.False(Directory.Exists(game.BackupRoot));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-030")]
    [Trait("Slice", "Backup")]
    public async Task ListBackups_returns_empty_for_a_game_that_has_never_been_backed_up()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = NewGame(world);

        var listing = await driver.ListArchivesAsync(game.CatalogPath, GameId);

        Assert.Empty(listing.Archives);
        Assert.False(Directory.Exists(game.ArchiveDir));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-031")]
    [Trait("Slice", "Backup")]
    public async Task ListBackups_returns_empty_rather_than_throwing_for_a_folder_it_cannot_read()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        if (Capabilities.DenyAcl(world.Root.Path) is { } why)
            Assert.Skip(why);
        var game = NewGame(world);
        SeedArchiveFile(game, "2026-07-25_143012.zip");
        LayoutGenerator.DenyRead(game.ArchiveDir);

        var listing = await driver.ListArchivesAsync(game.CatalogPath, GameId);

        Assert.Empty(listing.Archives);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-032")]
    [Trait("Slice", "Backup")]
    public async Task TryListBackups_returns_true_for_a_game_that_has_never_been_backed_up()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = NewGame(world);

        var listing = await driver.ListArchivesAsync(game.CatalogPath, GameId);

        Assert.True(listing.Readable);
        Assert.Empty(listing.Archives);
    }

    // "None yet" and "cannot look" differ: the restore pre-flight reports "folder not available"
    // instead of sending the user to make a first backup into a folder it just proved it cannot read.
    [Fact]
    [Trait("Behavior", "BHV-BACKUP-033")]
    [Trait("Slice", "Backup")]
    public async Task TryListBackups_returns_false_for_a_folder_it_cannot_read()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        if (Capabilities.DenyAcl(world.Root.Path) is { } why)
            Assert.Skip(why);
        var game = NewGame(world);
        SeedArchiveFile(game, "2026-07-25_143012.zip");
        LayoutGenerator.DenyRead(game.ArchiveDir);

        var listing = await driver.ListArchivesAsync(game.CatalogPath, GameId);

        Assert.False(listing.Readable);
        Assert.Empty(listing.Archives);
    }

    // OD8: v1 wrote a new archive on every request; v2 reuses the newest archive when the saves have
    // not changed since it was taken. Asserts the v2 expectation, so V1 skips it.
    [Fact]
    [Trait("Behavior", "BHV-BACKUP-034")]
    [Trait("Slice", "Backup")]
    [Trait("Decision", "OD8")]
    public async Task Backup_of_unchanged_saves_reuses_the_newest_archive()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithSaveFile(world);

        var first = await driver.BackupAsync(game.CatalogPath, GameId, Default, ct: TestContext.Current.CancellationToken);
        AssertWritten(first);
        var second = await driver.BackupAsync(game.CatalogPath, GameId, Default, ct: TestContext.Current.CancellationToken);

        Assert.Equal(OutcomeKind.Reused, second.Kind);
        AssertSamePath(first.ArchivePath, second.ArchivePath);
        Assert.Single(ArchiveInspector.ArchivesIn(game.ArchiveDir));
    }

    // ------------------------------------------------------------------ helpers

    /// <summary>One game under test: its catalog, its save folder and the backup folder it writes to.</summary>
    private sealed record Setup(string CatalogPath, string SaveDir, string BackupRoot)
    {
        /// <summary>Where this game's archives go: one folder per game id under the backup root.</summary>
        public string ArchiveDir => Path.Combine(BackupRoot, GameId);
    }

    /// <summary>A game with an empty save folder, backing up into the world's <c>backups</c> folder.</summary>
    private static Setup NewGame(TestWorld world, string? saveDirTemplate = null, string? backupRoot = null)
    {
        var saveDir = world.SaveDir(GameId);
        var root = backupRoot ?? world.BackupRoot;
        var catalog = world.WriteCatalog(root, (GameId, DisplayName, saveDirTemplate ?? saveDir));
        return new Setup(catalog, saveDir, root);
    }

    /// <summary>A game whose save folder holds one file.</summary>
    private static Setup WithSaveFile(TestWorld world, string fileName = "save.dat", string content = "payload")
    {
        var game = NewGame(world);
        world.WriteFile(Path.Combine("saves", GameId, fileName), content);
        return game;
    }

    /// <summary>
    /// Puts an archive file by name into the game's archive folder without running a backup, so the
    /// listing rules (order, exclusion, name parsing) are pinned against file names directly. A name that
    /// starts with a <c>yyyy-MM-dd_HHmmss</c> stamp gets that stamp as its write time, as a real backup would
    /// have, so a driver that orders by the name (v1) and one that orders by the write time (v2, WR-01) agree.
    /// </summary>
    private static string SeedArchiveFile(Setup game, string fileName, byte[]? bytes = null)
    {
        Directory.CreateDirectory(game.ArchiveDir);
        var path = Path.Combine(game.ArchiveDir, fileName);
        File.WriteAllBytes(path, bytes ?? []);
        if (fileName.Length >= 17
            && DateTime.TryParseExact(fileName[..17], "yyyy-MM-dd_HHmmss", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal, out var stamp))
        {
            File.SetLastWriteTimeUtc(path, stamp);
        }

        return path;
    }

    /// <summary>The archive holds exactly these file entries, in any order, ignoring a <c>.savegamebunker/</c> folder.</summary>
    private static void AssertEntries(string archive, params string[] expected)
    {
        var actual = ArchiveInspector.EntryNames(archive);
        Assert.True(
            actual.SetEquals(expected),
            $"Expected entries [{string.Join(", ", expected.Order())}] but the archive holds [{string.Join(", ", actual.Order())}].");
    }

    /// <summary>Succeeds only for a backup that wrote an archive, and says what happened otherwise.</summary>
    private static void AssertWritten(BackupOutcome outcome) =>
        Assert.True(
            outcome.Kind is OutcomeKind.Created or OutcomeKind.Partial,
            $"Expected a written archive but the backup ended {outcome.Kind} ({outcome.Failure}).");

    /// <summary>Two paths name the same file, whatever their slash style or letter case.</summary>
    private static void AssertSamePath(string? expected, string? actual)
    {
        Assert.NotNull(expected);
        Assert.NotNull(actual);
        Assert.Equal(Path.GetFullPath(expected), Path.GetFullPath(actual), ignoreCase: true);
    }
}
