using System.Globalization;
using System.IO.Compression;
using SavegameBunker.Acceptance.Driver;
using SavegameBunker.Acceptance.Layouts;
using SavegameBunker.Acceptance.World;

namespace SavegameBunker.Acceptance.Contracts;

/// <summary>
/// The second half of the backup slice: the pre-restore archive name, the size and the progress a
/// backup reports, free space, and every layout in which the backup folder and a save folder overlap.
/// A layout where the two are equal, nested or containing is refused in v2 (OD1), so each such test
/// carries <c>Decision OD1</c>, asserts the refusal through <see cref="IBackupDriver"/> (a failed
/// backup with <see cref="BackupFailureCode.LayoutOverlap"/>, nothing written, every existing file
/// byte-identical) and is skipped on v1 by <see cref="AcceptanceContract"/>. What v1 did in those layouts
/// (honoured them and stepped over the backup folder) is recorded in <c>behaviors/backup-overlap.md</c>
/// and is never asserted here. The one overlap-like layout that is not an overlap, <c>Backup</c> next to
/// <c>Backups</c>, stays decision-free: OD1 compares resolved paths on segment boundaries, not name prefixes.
/// Message wording is not part of the contract, as in <see cref="BackupContract"/>.
/// </summary>
public abstract class BackupLayoutContract : AcceptanceContract
{
    private const string GameId = "test-game";
    private const string DisplayName = "Test Game";

    private static readonly BackupRequest Default = new();

    /// <summary>A moment on an even second, so the ZIP format's two-second time resolution cannot round it away.</summary>
    private static readonly DateTime FixedStampUtc = new(2024, 3, 4, 10, 11, 12, DateTimeKind.Utc);

    // v1 wrote a safety backup with the suffix "-pre-restore" through BackupService's suffix overload and
    // listed it like any other archive. The driver has no suffix parameter, so the reading half is
    // asserted on an archive v1 wrote itself (Fixtures/archives/v1/pre-restore.zip); the writing half
    // is OD15 below.
    [Fact]
    [Trait("Behavior", "BHV-BACKUP-101")]
    [Trait("Slice", "Backup")]
    public async Task A_pre_restore_archive_written_by_v1_is_listed_with_its_kind()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = NewGame(world);
        Directory.CreateDirectory(game.ArchiveDir);
        var placed = Path.Combine(game.ArchiveDir, "2026-12-08_100341-pre-restore.zip");
        File.Copy(FixtureArchive("pre-restore.zip"), placed);

        var listing = await driver.ListArchivesAsync(game.CatalogPath, GameId);

        Assert.True(listing.Readable);
        var archive = Assert.Single(listing.Archives);
        AssertSamePath(placed, archive.FilePath);
        Assert.Equal(ArchiveNameKind.PreRestore, archive.NameKind);
    }

    // OD15: v1 took a "-pre-restore" safety backup before every restore, through the same backup code.
    // v2 asks first and writes none, so a backup never produces an archive of that kind.
    [Fact]
    [Trait("Behavior", "BHV-BACKUP-102")]
    [Trait("Slice", "Backup")]
    [Trait("Decision", "OD15")]
    public async Task A_backup_never_writes_a_pre_restore_archive()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithSaveFile(world);

        var outcome = await driver.BackupAsync(game.CatalogPath, GameId, Default, ct: TestContext.Current.CancellationToken);

        AssertWritten(outcome);
        Assert.Equal(ArchiveNameKind.Plain, outcome.NameKind);
        Assert.DoesNotContain(
            Directory.GetFiles(game.ArchiveDir),
            path => path.EndsWith("-pre-restore.zip", StringComparison.OrdinalIgnoreCase));
        var listing = await driver.ListArchivesAsync(game.CatalogPath, GameId);
        Assert.DoesNotContain(listing.Archives, archive => archive.NameKind == ArchiveNameKind.PreRestore);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-103")]
    [Trait("Slice", "Backup")]
    public async Task Backup_two_argument_overload_still_writes_an_unsuffixed_archive()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithSaveFile(world);

        var outcome = await driver.BackupAsync(game.CatalogPath, GameId, Default, ct: TestContext.Current.CancellationToken);

        AssertWritten(outcome);
        var archive = Assert.Single(ArchiveInspector.ArchivesIn(game.ArchiveDir));
        Assert.DoesNotContain("-pre-restore", Path.GetFileName(archive), StringComparison.Ordinal);
        Assert.Equal(ArchiveNameKind.Plain, outcome.NameKind);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-104")]
    [Trait("Slice", "Backup")]
    public void IsBackupRootReachable_reflects_existence_without_creating_anything()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var existing = NewGame(world, backupRoot: world.Root.Combine("existing-root"));
        Directory.CreateDirectory(existing.BackupRoot);
        var entriesBefore = Entries(world);

        Assert.True(driver.IsBackupRootReachable(existing.CatalogPath));

        var missing = NewGame(world, backupRoot: world.Root.Combine("never-created-root"));
        Assert.False(driver.IsBackupRootReachable(missing.CatalogPath));

        // A path no file system accepts; the catalog may refuse it or resolve it, and either way it is not reachable.
        var malformed = NewGame(world, backupRoot: "C:\\invalid\0path");
        Assert.False(driver.IsBackupRootReachable(malformed.CatalogPath));

        Assert.Equal(entriesBefore, Entries(world));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-105")]
    [Trait("Slice", "Backup")]
    public async Task A_backup_written_by_this_service_is_listed_by_it()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithSaveFile(world);

        var outcome = await driver.BackupAsync(game.CatalogPath, GameId, Default, ct: TestContext.Current.CancellationToken);

        AssertWritten(outcome);
        var archivePath = Assert.Single(ArchiveInspector.ArchivesIn(game.ArchiveDir));
        var archive = Assert.Single((await driver.ListArchivesAsync(game.CatalogPath, GameId)).Archives);
        AssertSamePath(archivePath, archive.FilePath);
        var expected = DateTime.ParseExact(
            Path.GetFileNameWithoutExtension(archivePath), "yyyy-MM-dd_HHmmss", CultureInfo.InvariantCulture);
        Assert.Equal(expected, archive.TakenAt);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-106")]
    [Trait("Slice", "Backup")]
    public async Task ComputeSaveDataSize_sums_the_lengths_of_every_archived_file()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithNestedSaves(world);

        var size = await driver.ComputeSaveDataSizeAsync(game.CatalogPath, GameId);

        Assert.Equal("payload".Length + "nested-payload".Length, size);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-107")]
    [Trait("Slice", "Backup")]
    public async Task ComputeSaveDataSize_returns_zero_and_does_not_throw_when_the_template_does_not_resolve()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = NewGame(world, saveDirTemplate: "%NOT_A_REAL_VARIABLE%/saves");

        var size = await driver.ComputeSaveDataSizeAsync(game.CatalogPath, GameId);

        Assert.Equal(0, size);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-108")]
    [Trait("Slice", "Backup")]
    public async Task ComputeSaveDataSize_returns_zero_and_does_not_throw_when_the_save_directory_does_not_exist()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = NewGame(world, saveDirTemplate: world.Root.Combine("never-created"));

        var size = await driver.ComputeSaveDataSizeAsync(game.CatalogPath, GameId);

        Assert.Equal(0, size);
    }

    // The size behind the progress bar must be what the archive holds, so a link the archive walk
    // steps over is not counted either.
    [Fact]
    [Trait("Behavior", "BHV-BACKUP-109")]
    [Trait("Slice", "Backup")]
    public async Task ComputeSaveDataSize_skips_a_symlinked_file_and_a_junction_exactly_as_the_archive_does()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        if (Capabilities.Junction(world.Root.Path) is { } junctionWhy)
            Assert.Skip(junctionWhy);
        if (Capabilities.Symlink(world.Root.Path) is { } symlinkWhy)
            Assert.Skip(symlinkWhy);
        var game = WithSaveFile(world);
        world.WriteFile(Path.Combine("linked-target", "linked.dat"), "linked-payload");
        LayoutGenerator.Junction(world.Root, Path.Combine("saves", GameId, "junction"), world.Root.Combine("linked-target"));
        var symlinkTarget = world.WriteFile("symlink-target.dat", "symlinked-payload");
        LayoutGenerator.FileSymlink(world.Root, Path.Combine("saves", GameId, "symlink.dat"), symlinkTarget);

        var computedSize = await driver.ComputeSaveDataSizeAsync(game.CatalogPath, GameId);
        var outcome = await driver.BackupAsync(game.CatalogPath, GameId, Default, ct: TestContext.Current.CancellationToken);

        AssertWritten(outcome);
        var archive = Assert.Single(ArchiveInspector.ArchivesIn(game.ArchiveDir));
        var archivedTotal = ArchiveInspector.EntryNames(archive).Sum(name => (long)ArchiveInspector.ReadEntryBytes(archive, name).Length);
        Assert.Equal(archivedTotal, computedSize);
        Assert.Equal("payload".Length, computedSize);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-110")]
    [Trait("Slice", "Backup")]
    public async Task Backup_with_a_progress_sink_reports_cumulative_bytes_matching_ComputeSaveDataSize()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithNestedSaves(world);
        var expectedTotal = await driver.ComputeSaveDataSizeAsync(game.CatalogPath, GameId);
        var progress = new RecordingProgress<long>();

        var outcome = await driver.BackupAsync(game.CatalogPath, GameId, Default, progress, TestContext.Current.CancellationToken);

        AssertWritten(outcome);
        var reports = progress.Values;
        Assert.True(reports.Count >= 2, "expected at least one report per archived file (two files)");
        Assert.True(reports.SequenceEqual(reports.Order()), "reports must be monotonically non-decreasing");
        Assert.Equal(expectedTotal, reports[^1]);
    }

    // A save dominated by one large file is the shape once-per-file reporting cannot make visible: it
    // would fire exactly once for this fixture, which this test pins as not enough.
    [Fact]
    [Trait("Behavior", "BHV-BACKUP-111")]
    [Trait("Slice", "Backup")]
    public async Task Backup_with_a_progress_sink_reports_multiple_times_during_a_single_large_file()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = NewGame(world);
        File.WriteAllBytes(Path.Combine(game.SaveDir, "save.dat"), new byte[5 * 1024 * 1024]);
        var expectedTotal = await driver.ComputeSaveDataSizeAsync(game.CatalogPath, GameId);
        var progress = new RecordingProgress<long>();

        var outcome = await driver.BackupAsync(game.CatalogPath, GameId, Default, progress, TestContext.Current.CancellationToken);

        AssertWritten(outcome);
        var reports = progress.Values;
        Assert.True(reports.Count >= 4, $"expected at least 4 reports for a 5 MB single file, got {reports.Count}");
        Assert.True(reports.SequenceEqual(reports.Order()), "reports must be monotonically non-decreasing");
        Assert.Equal(expectedTotal, reports[^1]);
    }

    // The user-visible promise that an archive entry keeps its file's last-write time. The ZIP format
    // stores local DOS time at two-second resolution, which is the tolerance (CONVENTIONS section 3).
    [Fact]
    [Trait("Behavior", "BHV-BACKUP-112")]
    [Trait("Slice", "Backup")]
    public async Task Backup_preserves_each_entrys_source_last_write_time()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = NewGame(world);
        var savePath = world.WriteFile(Path.Combine("saves", GameId, "save.dat"), "payload", FixedStampUtc);
        var nestedPath = world.WriteFile(Path.Combine("saves", GameId, "nested", "inner.dat"), "nested-payload", FixedStampUtc.AddHours(5));

        var outcome = await driver.BackupAsync(game.CatalogPath, GameId, Default, ct: TestContext.Current.CancellationToken);

        AssertWritten(outcome);
        using var zip = ZipFile.OpenRead(Assert.Single(ArchiveInspector.ArchivesIn(game.ArchiveDir)));
        AssertEntryTime(zip, "save.dat", File.GetLastWriteTime(savePath));
        AssertEntryTime(zip, "nested/inner.dat", File.GetLastWriteTime(nestedPath));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-113")]
    [Trait("Slice", "Backup")]
    public async Task Backup_with_no_progress_sink_still_writes_a_verified_archive()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithSaveFile(world);

        var outcome = await driver.BackupAsync(game.CatalogPath, GameId, Default, progress: null, ct: TestContext.Current.CancellationToken);

        AssertWritten(outcome);
        Assert.Single(ArchiveInspector.ArchivesIn(game.ArchiveDir));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-114")]
    [Trait("Slice", "Backup")]
    public async Task Backup_reports_no_progress_when_the_save_directory_check_fails()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = NewGame(world);
        var progress = new RecordingProgress<long>();

        var outcome = await driver.BackupAsync(game.CatalogPath, GameId, Default, progress, TestContext.Current.CancellationToken);

        Assert.Equal(OutcomeKind.Failed, outcome.Kind);
        Assert.Empty(progress.Values);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-115")]
    [Trait("Slice", "Backup")]
    public void TryGetAvailableFreeSpace_reports_a_positive_figure_for_a_fully_qualified_local_path()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();

        var free = driver.TryGetAvailableFreeSpace(world.Root.Path);

        Assert.NotNull(free);
        Assert.True(free > 0);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-116")]
    [Trait("Slice", "Backup")]
    public void TryGetAvailableFreeSpace_creates_nothing_on_disk()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var backupRoot = world.Root.Combine("never-created");
        var entriesBefore = Entries(world);

        var free = driver.TryGetAvailableFreeSpace(backupRoot);

        Assert.NotNull(free);
        Assert.False(Directory.Exists(backupRoot));
        Assert.Equal(entriesBefore, Entries(world));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-117")]
    [Trait("Slice", "Backup")]
    public void TryGetAvailableFreeSpace_returns_no_value_without_throwing_for_an_unmounted_drive_letter()
    {
        var driver = CreateDriver();
        var mounted = DriveInfo.GetDrives().Select(drive => char.ToUpperInvariant(drive.Name[0])).ToHashSet();
        var unmounted = Enumerable.Range('A', 'Z' - 'A' + 1).Select(c => (char)c).FirstOrDefault(letter => !mounted.Contains(letter));
        Assert.True(unmounted != default, "all 26 drive letters are mounted, so there is no unmounted one to ask about");

        var free = driver.TryGetAvailableFreeSpace($"{unmounted}:\\backups");

        Assert.Null(free);
    }

    // A UNC destination is a real input (the volume rule never excludes a share). The query must give
    // up quietly: DriveInfo rejects a UNC path, and no connection is attempted.
    [Fact]
    [Trait("Behavior", "BHV-BACKUP-118")]
    [Trait("Slice", "Backup")]
    public void TryGetAvailableFreeSpace_returns_no_value_without_throwing_for_a_unc_path()
    {
        var driver = CreateDriver();

        var free = driver.TryGetAvailableFreeSpace(@"\\nonexistent-server\share\backups");

        Assert.Null(free);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-119")]
    [Trait("Slice", "Backup")]
    public void TryGetAvailableFreeSpace_returns_no_value_without_throwing_for_an_empty_string()
    {
        var driver = CreateDriver();

        Assert.Null(driver.TryGetAvailableFreeSpace(""));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-120")]
    [Trait("Slice", "Backup")]
    public void TryGetAvailableFreeSpace_returns_no_value_without_throwing_for_a_string_with_no_drive_letter()
    {
        var driver = CreateDriver();

        Assert.Null(driver.TryGetAvailableFreeSpace("not-a-drive-path"));
    }

    // ------------------------------------------------------------------ overlapping layouts (OD1)

    // OD1 compares resolved paths on segment boundaries, never name prefixes: "Backups" is not inside
    // "Backup". v1 backs this layout up like any other and so does v2, so no decision is involved.
    [Fact]
    [Trait("Behavior", "BHV-BACKUP-121")]
    [Trait("Slice", "Backup")]
    public async Task A_backup_folder_that_only_shares_a_name_prefix_with_the_save_folder_is_not_an_overlap()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var layout = LayoutGenerator.Overlap(world.Root, OverlapKind.PrefixSibling);
        var catalog = world.WriteCatalog(layout.BackupRoot, (GameId, DisplayName, layout.SaveDir));

        var outcome = await driver.BackupAsync(catalog, GameId, Default, ct: TestContext.Current.CancellationToken);

        Assert.Equal(OutcomeKind.Created, outcome.Kind);
        var archive = Assert.Single(ArchiveInspector.ArchivesIn(Path.Combine(layout.BackupRoot, GameId)));
        AssertEntries(archive, "save.dat");
    }

    // v1 honoured these layouts and stepped over the backup folder so an archive never packed an
    // earlier one. v2 refuses them: the backup fails, nothing is written and every file that existed
    // before, the earlier archive and the saves included, is byte-identical afterwards.
    [Theory]
    [InlineData(OverlapKind.Equal)]
    [InlineData(OverlapKind.BackupInsideSave)]
    [InlineData(OverlapKind.SaveInsideBackup)]
    [Trait("Behavior", "BHV-BACKUP-122")]
    [Trait("Slice", "Backup")]
    [Trait("Decision", "OD1")]
    public async Task A_backup_folder_equal_to_containing_or_inside_the_save_folder_is_refused_and_writes_nothing(OverlapKind kind)
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var layout = LayoutGenerator.Overlap(world.Root, kind);
        var catalog = world.WriteCatalog(layout.BackupRoot, (GameId, DisplayName, layout.SaveDir));
        SeedEarlierArchive(Path.Combine(layout.BackupRoot, GameId));
        var before = SnapshotFiles(world);

        await AssertRefusedAsync(driver, catalog, GameId, world, before);
    }

    // The save folder sits where an archive folder lives: this game's own (<backupRoot>/<id>), another
    // game's (<backupRoot>/<other>) or below this game's own (<backupRoot>/<id>/saves). v1 packed
    // everything except the archives the app wrote by name; v2 refuses all three.
    [Theory]
    [InlineData(GameId)]
    [InlineData("other-game")]
    [InlineData(GameId + "/saves")]
    [Trait("Behavior", "BHV-BACKUP-123")]
    [Trait("Slice", "Backup")]
    [Trait("Decision", "OD1")]
    public async Task A_save_folder_at_or_below_an_archive_folder_is_refused_and_writes_nothing(string saveFolderBelowBackupRoot)
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var backupRoot = world.Root.Combine("bunker");
        var saveDir = Path.GetFullPath(Path.Combine(backupRoot, saveFolderBelowBackupRoot));
        Directory.CreateDirectory(saveDir);
        File.WriteAllText(Path.Combine(saveDir, "save.dat"), "payload");
        SeedEarlierArchive(saveDir);
        var catalog = world.WriteCatalog(backupRoot, (GameId, DisplayName, saveDir));
        var before = SnapshotFiles(world);

        await AssertRefusedAsync(driver, catalog, GameId, world, before);
    }

    // Two games share one save folder and the backup folder is that folder. Each game's archive folder
    // is inside the other game's save folder, so every backup would pack the other's archives; v1 stepped
    // over them, v2 refuses both games.
    [Fact]
    [Trait("Behavior", "BHV-BACKUP-124")]
    [Trait("Slice", "Backup")]
    [Trait("Decision", "OD1")]
    public async Task A_backup_folder_equal_to_a_save_folder_shared_by_two_games_is_refused_for_both()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var shared = world.Root.Combine("shared-saves");
        world.WriteFile(Path.Combine("shared-saves", "save.dat"), "payload");
        var catalog = world.WriteCatalog(shared, ("game-a", "Game A", shared), ("game-b", "Game B", shared));
        var before = SnapshotFiles(world);

        await AssertRefusedAsync(driver, catalog, "game-a", world, before);
        await AssertRefusedAsync(driver, catalog, "game-b", world, before);
    }

    // The only content of the save folder is the backup folder. v1 failed this one too, with a message
    // about "nothing but the backup folder"; v2 fails it as an overlap, before it looks at the content.
    [Fact]
    [Trait("Behavior", "BHV-BACKUP-125")]
    [Trait("Slice", "Backup")]
    [Trait("Decision", "OD1")]
    public async Task A_save_folder_holding_only_the_backup_folder_is_refused_and_leaves_its_archives_untouched()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var saveDir = world.Root.Combine("s4");
        var backupRoot = Path.Combine(saveDir, "bk");
        var oldArchive = Path.Combine(backupRoot, "old.zip");
        Directory.CreateDirectory(backupRoot);
        File.WriteAllText(oldArchive, "not a real archive");
        var catalog = world.WriteCatalog(backupRoot, (GameId, DisplayName, saveDir));
        var before = SnapshotFiles(world);

        await AssertRefusedAsync(driver, catalog, GameId, world, before);

        Assert.Empty(ArchiveInspector.ArchivesIn(Path.Combine(backupRoot, GameId)));
        Assert.Equal("not a real archive", File.ReadAllText(oldArchive));
    }

    // The backup folder is the save folder and the saves are in subfolders, with or without a file at
    // the top. v1 backed up the top file and warned that the subfolders were NOT in the backup, or failed
    // and named them; v2 refuses both shapes, because no part of the save set can be told apart from archives.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [Trait("Behavior", "BHV-BACKUP-126")]
    [Trait("Slice", "Backup")]
    [Trait("Decision", "OD1")]
    public async Task A_backup_folder_equal_to_a_save_folder_with_saves_in_subfolders_is_refused(bool withTopLevelFile)
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var saveDir = world.Root.Combine("eq");
        world.WriteFile(Path.Combine("eq", "profiles", "slot1.sav"), "payload");
        if (withTopLevelFile)
            world.WriteFile(Path.Combine("eq", "top.dat"), "payload");
        var catalog = world.WriteCatalog(saveDir, (GameId, DisplayName, saveDir));
        var before = SnapshotFiles(world);

        await AssertRefusedAsync(driver, catalog, GameId, world, before);
    }

    // A backup folder buried in a subfolder of the save folder (S\data\Backups beside S\data\slot.sav).
    // v1 walked the subfolder that contains the backup folder and archived the files beside it; v2
    // refuses the layout like any other containment, however deep.
    [Fact]
    [Trait("Behavior", "BHV-BACKUP-127")]
    [Trait("Slice", "Backup")]
    [Trait("Decision", "OD1")]
    public async Task A_backup_folder_nested_deeper_inside_the_save_folder_is_refused()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var saveDir = world.Root.Combine("nest");
        var backupRoot = Path.Combine(saveDir, "data", "Backups");
        Directory.CreateDirectory(backupRoot);
        world.WriteFile(Path.Combine("nest", "data", "slot.sav"), "payload");
        SeedEarlierArchive(Path.Combine(backupRoot, GameId));
        var catalog = world.WriteCatalog(backupRoot, (GameId, DisplayName, saveDir));
        var before = SnapshotFiles(world);

        await AssertRefusedAsync(driver, catalog, GameId, world, before);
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
    private static Setup WithSaveFile(TestWorld world)
    {
        var game = NewGame(world);
        world.WriteFile(Path.Combine("saves", GameId, "save.dat"), "payload");
        return game;
    }

    /// <summary>A game whose save folder holds <c>save.dat</c> and <c>nested/inner.dat</c>, so the archive has structure.</summary>
    private static Setup WithNestedSaves(TestWorld world)
    {
        var game = WithSaveFile(world);
        world.WriteFile(Path.Combine("saves", GameId, "nested", "inner.dat"), "nested-payload");
        return game;
    }

    /// <summary>The path of a static archive the v1 engine wrote, copied beside the test assembly.</summary>
    private static string FixtureArchive(string name) =>
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "archives", "v1", name);

    /// <summary>Every file and folder below the world's root, sorted, so "created nothing" is a comparison of two lists.</summary>
    private static List<string> Entries(TestWorld world) =>
        Directory.GetFileSystemEntries(world.Root.Path, "*", SearchOption.AllDirectories)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();

    /// <summary>Puts an earlier archive with known bytes into <paramref name="archiveDir"/>, the file a refusal must leave alone.</summary>
    private static void SeedEarlierArchive(string archiveDir)
    {
        Directory.CreateDirectory(archiveDir);
        File.WriteAllBytes(Path.Combine(archiveDir, "2020-01-01_000000.zip"), [1, 2, 3]);
    }

    /// <summary>Every file below the world's root with its bytes, keyed by path relative to the root.</summary>
    private static Dictionary<string, byte[]> SnapshotFiles(TestWorld world) =>
        Directory.GetFiles(world.Root.Path, "*", SearchOption.AllDirectories)
            .ToDictionary(
                path => Path.GetRelativePath(world.Root.Path, path),
                File.ReadAllBytes,
                StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The backup is refused as an overlap: failed with <see cref="BackupFailureCode.LayoutOverlap"/>, no
    /// archive path, and the files below the root are exactly those of <paramref name="before"/>, byte for byte.
    /// </summary>
    private static async Task AssertRefusedAsync(
        IBackupDriver driver,
        string catalogPath,
        string gameId,
        TestWorld world,
        Dictionary<string, byte[]> before)
    {
        var outcome = await driver.BackupAsync(catalogPath, gameId, Default, ct: TestContext.Current.CancellationToken);

        Assert.Equal(OutcomeKind.Failed, outcome.Kind);
        Assert.Equal(BackupFailureCode.LayoutOverlap, outcome.Failure);
        Assert.Null(outcome.ArchivePath);
        var after = SnapshotFiles(world);
        Assert.Equal(before.Keys.Order(StringComparer.OrdinalIgnoreCase), after.Keys.Order(StringComparer.OrdinalIgnoreCase));
        foreach (var (path, bytes) in before)
            Assert.True(bytes.AsSpan().SequenceEqual(after[path]), $"'{path}' changed during a refused backup.");
    }

    /// <summary>The archive holds exactly these file entries, in any order, ignoring a <c>.savegamebunker/</c> folder.</summary>
    private static void AssertEntries(string archive, params string[] expected)
    {
        var actual = ArchiveInspector.EntryNames(archive);
        Assert.True(
            actual.SetEquals(expected),
            $"Expected entries [{string.Join(", ", expected.Order())}] but the archive holds [{string.Join(", ", actual.Order())}].");
    }

    /// <summary>The entry exists and carries the source file's last-write time within the ZIP format's two seconds.</summary>
    private static void AssertEntryTime(ZipArchive zip, string name, DateTime sourceLastWrite)
    {
        var entry = Assert.Single(zip.Entries, e => e.FullName.Replace('\\', '/') == name);
        var difference = Math.Abs((entry.LastWriteTime.LocalDateTime - sourceLastWrite).TotalSeconds);
        Assert.True(difference <= 2, $"expected an entry time near {sourceLastWrite:O} for '{name}', got {entry.LastWriteTime.LocalDateTime:O}");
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
