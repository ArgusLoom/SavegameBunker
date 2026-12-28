using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using SavegameBunker.Acceptance.Driver;
using SavegameBunker.Acceptance.Layouts;
using SavegameBunker.Acceptance.World;

namespace SavegameBunker.Acceptance.Contracts;

/// <summary>
/// What a restore does to the current saves, the only destructive operation of the app: the order of
/// its steps as observable state after each failure point, the safety copy, the question it asks, the
/// three progress steps and the limits on an archive. Asserted through <see cref="IRestoreDriver"/>
/// only; archives to restore come from <see cref="IBackupDriver.BackupAsync"/> or from the fixture
/// corpus, and a test never extracts one. A declined restore is <see cref="OutcomeKind.Declined"/> and
/// carries the question it asked, so it can never be mistaken for a restore that changed nothing.
/// Message wording is not part of the contract: a failure is a <see cref="RestoreFailureCode"/> plus
/// the <see cref="RestoreOutcome.Subject"/> and <see cref="RestoreOutcome.Detail"/> the message names.
/// Every test runs inside its own <see cref="TestWorld"/>, never against real save data.
/// </summary>
public abstract class RestoreContract : AcceptanceContract
{
    private const string GameId = "test-game";
    private const string DisplayName = "Test Game";

    // The names v1 gave the two kinds of sibling a killed restore leaves beside the save folder. A
    // later engine meets them as leftovers of a v1 run, so the layouts that seed them keep these names.
    private const string TmpMarker = ".savegamebunker-restore-tmp-";
    private const string OldMarker = ".savegamebunker-restore-old-";

    // What restore accepts of an untrusted archive (SPEC, known limits): at most this many files, and at
    // most 32 GiB declared. The declared size is built from entries of just under 4 GiB, so no ZIP64
    // record is needed: eight of them are 30 GiB, nine are 33.75 GiB.
    private const int MaxEntries = 100_000;
    private const uint DeclaredBytesPerEntry = 0xF0000000;

    // ------------------------------------------------------------------ the round trip

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-001")]
    [Trait("Slice", "Restore")]
    public async Task Round_trip_restores_a_nested_save_tree_backed_up_by_BackupService()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithNestedSaves(world);
        var archive = await BackUpAsync(driver, game);

        Directory.Delete(game.SaveDir, recursive: true);
        Directory.CreateDirectory(game.SaveDir);
        File.WriteAllText(Path.Combine(game.SaveDir, "mutated.dat"), "mutated");

        var outcome = await RestoreAsync(driver, game, archive);

        AssertRestored(outcome);
        Assert.False(File.Exists(Path.Combine(game.SaveDir, "mutated.dat")));
        Assert.Equal("payload", File.ReadAllText(Path.Combine(game.SaveDir, "save.dat")));
        Assert.Equal("nested-payload", File.ReadAllText(Path.Combine(game.SaveDir, "nested", "inner.dat")));
    }

    // ------------------------------------------------------------------ the safety copy and the question

    // A safety backup that could not read a file (locked by the game, say) does not cover what the swap
    // would delete. OD13 moves the question before anything is written and OD20 moves the readability
    // check before any write: v1 wrote the safety archive first, never asked, and deleted it again; v2
    // asks once, then stops before writing, naming the file it could not read.
    [Fact]
    [Trait("Behavior", "BHV-RESTORE-002")]
    [Trait("Slice", "Restore")]
    [Trait("Decision", "OD13")]
    [Trait("Decision", "OD20")]
    public async Task Restore_aborts_when_the_safety_backup_could_not_read_every_file()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        if (Capabilities.FileLock(world.Root.Path) is { } why)
            Assert.Skip(why);
        var game = WithSaveFile(world);
        var archive = await BackUpAsync(driver, game);
        var locked = world.WriteFile(Path.Combine("saves", GameId, "locked.dat"), "only copy");

        RestoreOutcome outcome;
        using (LayoutGenerator.LockedFile(locked))
        {
            outcome = await RestoreAsync(driver, game, archive);
        }

        Assert.Equal(OutcomeKind.Failed, outcome.Kind);
        Assert.Equal(RestoreFailureCode.SafetyBackupIncomplete, outcome.Failure);
        Assert.Contains(outcome.Warnings, w => w.Kind == RestoreWarningKind.SkippedPath
                                               && w.Path!.Contains("locked.dat", StringComparison.Ordinal));
        Assert.Single(outcome.Prompts);
        Assert.Null(outcome.SafetyArchivePath);
        Assert.Equal([archive], ArchiveInspector.ArchivesIn(game.ArchiveDir), PathComparer);
        Assert.Equal("only copy", File.ReadAllText(locked));
    }

    // OD15: a safety copy is an ordinary backup and the result names it. v1 wrote a "-pre-restore"
    // archive; v2's archive is plain, often a reused one, and no new archive carries the suffix.
    [Fact]
    [Trait("Behavior", "BHV-RESTORE-003")]
    [Trait("Slice", "Restore")]
    [Trait("Decision", "OD15")]
    public async Task Restore_writes_a_pre_restore_safety_backup_before_swapping_in_the_restored_contents()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithSaveFile(world);
        var archive = await BackUpAsync(driver, game);
        File.WriteAllText(Path.Combine(game.SaveDir, "save.dat"), "current-before-restore");

        var outcome = await RestoreAsync(driver, game, archive);

        AssertRestored(outcome);
        var safety = outcome.SafetyArchivePath;
        Assert.NotNull(safety);
        Assert.True(File.Exists(safety));
        Assert.Equal(ArchiveNameKind.Plain, outcome.SafetyNameKind);
        Assert.Contains(ArchiveInspector.ArchivesIn(game.ArchiveDir), a => SamePath(a, safety));
        Assert.DoesNotContain(ArchiveInspector.ArchivesIn(game.ArchiveDir), a => a.EndsWith("-pre-restore.zip", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("current-before-restore", Encoding.UTF8.GetString(ArchiveInspector.ReadEntryBytes(safety, "save.dat")));
        Assert.Equal("payload", File.ReadAllText(Path.Combine(game.SaveDir, "save.dat")));
    }

    // A list that still matches the saves says nothing about the bytes behind it: the newest backup of the
    // saves as they are is damaged in place, so neither "Back up" nor a restore may let it stand for them.
    [Fact]
    [Trait("Behavior", "BHV-RESTORE-161")]
    [Trait("Slice", "Restore")]
    public async Task A_newest_backup_with_a_matching_manifest_and_a_corrupt_payload_is_never_the_safety_copy()
    {
        var driver = CreateDriver();

        using (var world = TestWorld.Create())
        {
            var (game, _, newest, _) = await DamagedNewestAsync(driver, world);

            var again = await driver.BackupAsync(
                game.CatalogPath, GameId, new BackupRequest(AllowReuse: true), ct: TestContext.Current.CancellationToken);

            Assert.Equal(OutcomeKind.Created, again.Kind);
            Assert.False(SamePath(newest, again.ArchivePath!));
        }

        using (var world = TestWorld.Create())
        {
            var (game, older, newest, damaged) = await DamagedNewestAsync(driver, world);

            var outcome = await RestoreAsync(driver, game, older);

            AssertRestored(outcome);
            var safety = outcome.SafetyArchivePath;
            Assert.NotNull(safety);
            Assert.False(SamePath(newest, safety));
            Assert.False(SamePath(older, safety));
            Assert.Equal(SecondSaves, Encoding.UTF8.GetString(ArchiveInspector.ReadEntryBytes(safety, "save.dat")));
            Assert.Equal(damaged, File.ReadAllBytes(newest));
            Assert.Equal(FirstSaves, File.ReadAllText(Path.Combine(game.SaveDir, "save.dat")));
        }
    }

    private const string FirstSaves = "the first saves, long enough that one flipped byte of them matters";
    private const string SecondSaves = "the second saves, long enough that one flipped byte of them matters";

    // Two backups of two states of the saves; then one byte of the newer one's packed save is flipped.
    private static async Task<(Setup Game, string Older, string Newest, byte[] Damaged)> DamagedNewestAsync(IEngineDriver driver, TestWorld world)
    {
        var game = NewGame(world);
        var save = Path.Combine("saves", GameId, "save.dat");
        world.WriteFile(save, FirstSaves);
        var older = await BackUpAsync(driver, game);
        await driver.NextBackupMomentAsync();
        world.WriteFile(save, SecondSaves);
        var newest = await BackUpAsync(driver, game);
        await driver.NextBackupMomentAsync();
        FlipPackedByte(newest, "save.dat");
        return (game, older, newest, File.ReadAllBytes(newest));
    }

    // One byte in the middle of the entry's packed data, found through its local header: the ZIP still opens and
    // its list of files is untouched.
    private static void FlipPackedByte(string archive, string entryName)
    {
        var bytes = File.ReadAllBytes(archive);
        var name = Encoding.UTF8.GetBytes(entryName);
        for (var offset = 0; offset + 30 + name.Length < bytes.Length; offset++)
        {
            if (bytes.AsSpan(offset, 4).SequenceEqual("PK\u0003\u0004"u8)
                && BitConverter.ToUInt16(bytes, offset + 26) == name.Length
                && bytes.AsSpan(offset + 30, name.Length).SequenceEqual(name))
            {
                int packed;
                using (var zip = ZipFile.OpenRead(archive))
                {
                    packed = (int)zip.GetEntry(entryName)!.CompressedLength;
                }

                bytes[offset + 30 + name.Length + BitConverter.ToUInt16(bytes, offset + 28) + (packed / 2)] ^= 0x01;
                File.WriteAllBytes(archive, bytes);
                return;
            }
        }

        Assert.Fail($"The archive has no local entry named {entryName}.");
    }

    // HasAnyFile must not read a symlinked file as "something to protect": the safety backup skips that
    // exact file and would otherwise refuse the folder as empty, aborting before extraction ever runs.
    [Fact]
    [Trait("Behavior", "BHV-RESTORE-004")]
    [Trait("Slice", "Restore")]
    public async Task A_save_dir_containing_only_a_symlinked_file_still_restores_without_a_doomed_safety_backup()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        if (Capabilities.Symlink(world.Root.Path) is { } why)
            Assert.Skip(why);
        var game = WithSaveFile(world);
        var archive = await BackUpAsync(driver, game);
        File.Delete(Path.Combine(game.SaveDir, "save.dat"));
        var target = world.WriteFile("linked-target.dat", "linked-payload");
        LayoutGenerator.FileSymlink(world.Root, Path.Combine("saves", GameId, "save.dat"), target);

        var outcome = await RestoreAsync(driver, game, archive);

        AssertRestored(outcome);
        Assert.Equal("payload", File.ReadAllText(Path.Combine(game.SaveDir, "save.dat")));
        Assert.Null(outcome.SafetyArchivePath);
        Assert.Equal([archive], ArchiveInspector.ArchivesIn(game.ArchiveDir), PathComparer);
    }

    // OD13: the question comes before anything is written. v1 wrote the safety archive first, so the
    // question showed it; v2 asks while the archive folder still holds only what the user already had.
    [Fact]
    [Trait("Behavior", "BHV-RESTORE-005")]
    [Trait("Slice", "Restore")]
    [Trait("Decision", "OD13")]
    public async Task Confirm_is_invoked_once_with_a_safety_backup_already_on_disk_and_save_dir_still_pre_restore()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithSaveFile(world);
        var archive = await BackUpAsync(driver, game);
        File.WriteAllText(Path.Combine(game.SaveDir, "save.dat"), "still-here-when-confirm-runs");

        string? saveContentAtPromptTime = null;
        var outcome = await RestoreAsync(driver, game, archive, _ =>
        {
            saveContentAtPromptTime = File.ReadAllText(Path.Combine(game.SaveDir, "save.dat"));
            return true;
        });

        AssertRestored(outcome);
        var record = Assert.Single(outcome.Prompts);
        Assert.True(record.Answer);
        AssertSamePath(game.SaveDir, record.Info.SaveFolder);
        Assert.Null(record.Info.SafetyArchivePath);
        Assert.Equal([archive], record.Info.ArchivesPresent, PathComparer);
        Assert.Equal("still-here-when-confirm-runs", saveContentAtPromptTime);
    }

    // "Declining changes nothing" (SPEC): a declined restore is Declined, carries the question it asked
    // and its "no", and leaves no archive and no restore folder behind. v1 reached the same end state by
    // writing a safety archive and deleting it again; the end state is what is asserted here.
    [Fact]
    [Trait("Behavior", "BHV-RESTORE-006")]
    [Trait("Slice", "Restore")]
    public async Task Declining_confirmation_leaves_the_save_directory_unchanged_and_no_restore_sibling_behind()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithSaveFile(world);
        var archive = await BackUpAsync(driver, game);
        File.WriteAllText(Path.Combine(game.SaveDir, "save.dat"), "unchanged-content");

        var outcome = await RestoreAsync(driver, game, archive, _ => false);

        Assert.Equal(OutcomeKind.Declined, outcome.Kind);
        var record = Assert.Single(outcome.Prompts);
        Assert.False(record.Answer);
        Assert.Null(outcome.Failure);
        Assert.Null(outcome.SafetyArchivePath);
        Assert.Equal("unchanged-content", File.ReadAllText(Path.Combine(game.SaveDir, "save.dat")));
        Assert.Equal([archive], ArchiveInspector.ArchivesIn(game.ArchiveDir), PathComparer);
        AssertNothingBesideTheSaveFolder(game.SaveDir);
    }

    // Restore is refused, not declined, when the layout would delete archives: no question is asked and
    // no file below the root changes. (v1 backed up into this layout to get an archive; the archive here
    // is a fixture, because OD1 refuses the backup, and the refusal itself is the same in both.)
    [Fact]
    [Trait("Behavior", "BHV-RESTORE-007")]
    [Trait("Slice", "Restore")]
    public async Task Restore_is_refused_when_the_backup_folder_sits_inside_the_save_folder()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var saveDir = world.SaveDir(GameId);
        var backupRoot = Path.Combine(saveDir, "Backups");
        world.WriteFile(Path.Combine("saves", GameId, "save.dat"), "payload");
        var archive = SeedFixtureArchive(Path.Combine(backupRoot, GameId));
        var catalog = world.WriteCatalog(backupRoot, (GameId, DisplayName, saveDir));

        await AssertRefusedAsync(driver, world, catalog, GameId, archive);

        Assert.Single(ArchiveInspector.ArchivesIn(Path.Combine(backupRoot, GameId)));
    }

    // v1 wrote its test around a backup folder that could not be written, but the archive it restored lay
    // in another folder than the one the catalog names, so the restore was refused as "not a backup of
    // this game" before any safety backup was tried. The call is ported as v1 made it; the safety
    // backup that really fails is BHV-RESTORE-026.
    [Fact]
    [Trait("Behavior", "BHV-RESTORE-008")]
    [Trait("Slice", "Restore")]
    public async Task Safety_backup_failure_aborts_before_confirm_and_leaves_the_save_directory_untouched()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithSaveFile(world);
        var archive = await BackUpAsync(driver, game);
        File.WriteAllText(Path.Combine(game.SaveDir, "save.dat"), "must-survive");

        // A file, not a folder, sits where this game's archive folder would be.
        var unwritableRoot = world.Root.Combine("unwritable-backups");
        Directory.CreateDirectory(unwritableRoot);
        File.WriteAllText(Path.Combine(unwritableRoot, GameId), "not a directory");
        var catalog = world.WriteCatalog(unwritableRoot, (GameId, DisplayName, game.SaveDir));

        var outcome = await RestoreAsync(driver, game, archive, catalogPath: catalog);

        Assert.Equal(OutcomeKind.Failed, outcome.Kind);
        Assert.Equal(RestoreFailureCode.ArchiveNotInBackupFolder, outcome.Failure);
        Assert.Empty(outcome.Prompts);
        Assert.Equal("must-survive", File.ReadAllText(Path.Combine(game.SaveDir, "save.dat")));
    }

    // Nothing to protect: a missing or empty save folder is the classic restore, and the safety step is
    // walked with no work. The question names no safety archive and none is written.
    [Fact]
    [Trait("Behavior", "BHV-RESTORE-009")]
    [Trait("Slice", "Restore")]
    public async Task Restoring_into_a_missing_save_directory_skips_the_safety_backup_and_completes()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithNestedSaves(world);
        var archive = await BackUpAsync(driver, game);
        Directory.Delete(game.SaveDir, recursive: true);
        Assert.False(Directory.Exists(game.SaveDir));

        var outcome = await RestoreAsync(driver, game, archive);

        AssertRestored(outcome);
        Assert.Null(Assert.Single(outcome.Prompts).Info.SafetyArchivePath);
        Assert.Null(outcome.SafetyArchivePath);
        Assert.Equal([archive], ArchiveInspector.ArchivesIn(game.ArchiveDir), PathComparer);
        Assert.True(File.Exists(Path.Combine(game.SaveDir, "save.dat")));
        Assert.True(File.Exists(Path.Combine(game.SaveDir, "nested", "inner.dat")));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-010")]
    [Trait("Slice", "Restore")]
    public async Task Restoring_into_an_existing_empty_save_directory_skips_the_safety_backup_and_completes()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithNestedSaves(world);
        var archive = await BackUpAsync(driver, game);
        Directory.Delete(game.SaveDir, recursive: true);
        Directory.CreateDirectory(game.SaveDir);

        var outcome = await RestoreAsync(driver, game, archive);

        AssertRestored(outcome);
        Assert.Null(Assert.Single(outcome.Prompts).Info.SafetyArchivePath);
        Assert.Null(outcome.SafetyArchivePath);
        Assert.Equal([archive], ArchiveInspector.ArchivesIn(game.ArchiveDir), PathComparer);
        Assert.True(File.Exists(Path.Combine(game.SaveDir, "save.dat")));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-011")]
    [Trait("Slice", "Restore")]
    public async Task An_archive_containing_a_zero_byte_file_round_trips_and_verifies()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = NewGame(world);
        File.WriteAllBytes(Path.Combine(game.SaveDir, "empty.dat"), []);
        var archive = await BackUpAsync(driver, game);
        File.Delete(Path.Combine(game.SaveDir, "empty.dat"));
        File.WriteAllText(Path.Combine(game.SaveDir, "mutated.dat"), "changed");

        var outcome = await RestoreAsync(driver, game, archive);

        AssertRestored(outcome);
        Assert.True(File.Exists(Path.Combine(game.SaveDir, "empty.dat")));
        Assert.Equal(0, new FileInfo(Path.Combine(game.SaveDir, "empty.dat")).Length);
        Assert.False(File.Exists(Path.Combine(game.SaveDir, "mutated.dat")));
    }

    // OD8 and OD15: v1 wrote one distinct "-pre-restore" archive per restore, so two restores left two.
    // v2's safety copy is an ordinary backup that may be the reused one, so the promise that remains is
    // that each result names an archive holding the set that was replaced, no archive carries the suffix,
    // and a restore never deletes an archive: the first safety copy outlives the second restore.
    [Fact]
    [Trait("Behavior", "BHV-RESTORE-012")]
    [Trait("Slice", "Restore")]
    [Trait("Decision", "OD8")]
    [Trait("Decision", "OD15")]
    public async Task Restoring_the_same_archive_twice_succeeds_twice_with_two_distinct_safety_backups_and_identical_final_contents()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithNestedSaves(world);
        var archive = await BackUpAsync(driver, game);

        var first = await RestoreAsync(driver, game, archive);
        AssertRestored(first);
        await driver.NextBackupMomentAsync();
        var second = await RestoreAsync(driver, game, archive);
        AssertRestored(second);

        foreach (var outcome in new[] { first, second })
        {
            var safety = outcome.SafetyArchivePath;
            Assert.NotNull(safety);
            Assert.True(File.Exists(safety));
            Assert.Equal(ArchiveNameKind.Plain, outcome.SafetyNameKind);
            AssertEntries(safety, "save.dat", "nested/inner.dat");
        }

        Assert.True(File.Exists(first.SafetyArchivePath));
        Assert.DoesNotContain(ArchiveInspector.ArchivesIn(game.ArchiveDir), a => a.EndsWith("-pre-restore.zip", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("payload", File.ReadAllText(Path.Combine(game.SaveDir, "save.dat")));
        Assert.Equal("nested-payload", File.ReadAllText(Path.Combine(game.SaveDir, "nested", "inner.dat")));
    }

    // ------------------------------------------------------------------ failure points of the order

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-013")]
    [Trait("Slice", "Restore")]
    public async Task A_truncated_archive_fails_extraction_leaves_the_save_dir_unchanged_and_removes_the_temp_dir()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithSaveFile(world);
        var archive = await BackUpAsync(driver, game);
        var bytes = File.ReadAllBytes(archive);
        File.WriteAllBytes(archive, bytes[..(bytes.Length / 2)]);
        var snapshot = Snapshot(game.SaveDir);

        var outcome = await RestoreAsync(driver, game, archive);

        AssertFailed(outcome, RestoreFailureCode.ArchiveUnreadable);
        Assert.Equal(DisplayName, outcome.Subject);
        Assert.Equal(snapshot, Snapshot(game.SaveDir));
        AssertNothingBesideTheSaveFolder(game.SaveDir);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-014")]
    [Trait("Slice", "Restore")]
    public async Task A_plain_text_file_renamed_to_zip_fails_extraction_and_leaves_the_save_dir_unchanged()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithSaveFile(world);
        Directory.CreateDirectory(game.ArchiveDir);
        var notAnArchive = Path.Combine(game.ArchiveDir, "fake.zip");
        File.WriteAllText(notAnArchive, "not a zip file at all");
        var snapshot = Snapshot(game.SaveDir);

        var outcome = await RestoreAsync(driver, game, notAnArchive);

        AssertFailed(outcome, RestoreFailureCode.ArchiveUnreadable);
        Assert.Equal(DisplayName, outcome.Subject);
        Assert.Equal(snapshot, Snapshot(game.SaveDir));
        AssertNothingBesideTheSaveFolder(game.SaveDir);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-015")]
    [Trait("Slice", "Restore")]
    public async Task A_zero_byte_archive_file_fails_extraction_and_leaves_the_save_dir_unchanged()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithSaveFile(world);
        Directory.CreateDirectory(game.ArchiveDir);
        var zeroByteArchive = Path.Combine(game.ArchiveDir, "empty.zip");
        File.WriteAllBytes(zeroByteArchive, []);
        var snapshot = Snapshot(game.SaveDir);

        var outcome = await RestoreAsync(driver, game, zeroByteArchive);

        AssertFailed(outcome, RestoreFailureCode.ArchiveUnreadable);
        Assert.Equal(DisplayName, outcome.Subject);
        Assert.Equal(snapshot, Snapshot(game.SaveDir));
        AssertNothingBesideTheSaveFolder(game.SaveDir);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-016")]
    [Trait("Slice", "Restore")]
    public async Task A_missing_archive_path_fails_extraction_and_leaves_the_save_dir_unchanged()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithSaveFile(world);
        var missingArchive = Path.Combine(game.ArchiveDir, "does-not-exist.zip");
        var snapshot = Snapshot(game.SaveDir);

        var outcome = await RestoreAsync(driver, game, missingArchive);

        AssertFailed(outcome, RestoreFailureCode.ArchiveUnreadable);
        Assert.Equal(DisplayName, outcome.Subject);
        Assert.Equal(snapshot, Snapshot(game.SaveDir));
        AssertNothingBesideTheSaveFolder(game.SaveDir);
    }

    // A structurally valid archive whose one entry name uses a backslash: extraction lands the file at
    // "sub/file.dat" on Windows while the archive-side key is the raw name, so the two disagree without any
    // binary corruption. The failure names the archive and the file, and nothing is swapped in.
    [Fact]
    [Trait("Behavior", "BHV-RESTORE-017")]
    [Trait("Slice", "Restore")]
    public async Task A_verification_mismatch_names_the_archive_path_and_detail_and_removes_the_temp_dir()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithSaveFile(world);
        Directory.CreateDirectory(game.ArchiveDir);
        var crafted = Path.Combine(game.ArchiveDir, "crafted.zip");
        using (var zip = ZipFile.Open(crafted, ZipArchiveMode.Create))
        {
            var entry = zip.CreateEntry("sub\\file.dat");
            using var writer = new StreamWriter(entry.Open());
            writer.Write("nested-content");
        }

        var snapshot = Snapshot(game.SaveDir);

        var outcome = await RestoreAsync(driver, game, crafted);

        AssertFailed(outcome, RestoreFailureCode.VerificationFailed);
        AssertSamePath(crafted, outcome.Subject);
        Assert.Contains("sub/file.dat", outcome.Detail, StringComparison.Ordinal);
        Assert.Equal(snapshot, Snapshot(game.SaveDir));
        AssertNothingBesideTheSaveFolder(game.SaveDir);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-018")]
    [Trait("Slice", "Restore")]
    public async Task Repeating_a_failed_restore_produces_the_identical_error_twice_with_no_growing_debris()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithSaveFile(world);
        var archive = await BackUpAsync(driver, game);
        var bytes = File.ReadAllBytes(archive);
        File.WriteAllBytes(archive, bytes[..(bytes.Length / 2)]);

        var first = await RestoreAsync(driver, game, archive);
        AssertFailed(first, RestoreFailureCode.ArchiveUnreadable);
        var siblingsAfterFirst = SiblingFolders(game.SaveDir);

        // Distinct seconds keep the two attempts' own safety backups from colliding on a file name, so
        // the second attempt fails on the truncated archive again and not on the backup.
        await driver.NextBackupMomentAsync();

        var second = await RestoreAsync(driver, game, archive);
        AssertFailed(second, RestoreFailureCode.ArchiveUnreadable);
        var siblingsAfterSecond = SiblingFolders(game.SaveDir);

        Assert.Equal(first.Failure, second.Failure);
        Assert.Equal(first.Subject, second.Subject);
        Assert.Equal(first.Detail, second.Detail);
        Assert.Empty(siblingsAfterFirst);
        Assert.Equal(siblingsAfterFirst.Count, siblingsAfterSecond.Count);
    }

    // A held handle on a file inside the save folder blocks the rename of the folder the way a running game
    // holding its save open would, while still allowing the reads the safety backup and extraction need.
    // The old folder must stay whole and the extracted copy must go.
    [Fact]
    [Trait("Behavior", "BHV-RESTORE-019")]
    [Trait("Slice", "Restore")]
    public async Task A_locked_save_folder_fails_the_remove_old_step_leaves_the_save_dir_intact_and_removes_the_temp_dir()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        if (Capabilities.WindowsOnly("file-lock", "a held FileShare.ReadWrite|Delete handle does not block Directory.Move") is { } why)
            Assert.Skip(why);
        var game = WithNestedSaves(world);
        var archive = await BackUpAsync(driver, game);
        var snapshot = Snapshot(game.SaveDir);
        var lockedFile = Path.Combine(game.SaveDir, "nested", "inner.dat");

        RestoreOutcome outcome;
        using (FileHold.Open(lockedFile, FileShare.ReadWrite | FileShare.Delete))
        {
            outcome = await RestoreAsync(driver, game, archive);
        }

        AssertFailed(outcome, RestoreFailureCode.SwapFailed);
        Assert.Equal(DisplayName, outcome.Subject);
        Assert.Equal(snapshot, Snapshot(game.SaveDir));
        AssertNothingBesideTheSaveFolder(game.SaveDir);
    }

    // ------------------------------------------------------------------ leftovers of an earlier run

    // A "-old-" sibling is the live save data an earlier run's final swap failed to put back: the one copy of
    // the user's data that still exists, so it is never deleted. A "-tmp-" sibling is disposable extraction
    // debris: after the next restore it is gone, or reported (RST-10).
    [Fact]
    [Trait("Behavior", "BHV-RESTORE-020")]
    [Trait("Slice", "Restore")]
    public async Task CleanStaleRestoreTemp_clears_leftover_tmp_siblings_but_never_old_siblings()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithSaveFile(world);
        var archive = await BackUpAsync(driver, game);
        var staleTmp = $"{game.SaveDir}{TmpMarker}{Guid.NewGuid():N}";
        var staleOld = $"{game.SaveDir}{OldMarker}{Guid.NewGuid():N}";
        Directory.CreateDirectory(staleTmp);
        Directory.CreateDirectory(staleOld);
        File.WriteAllText(Path.Combine(staleTmp, "leftover.dat"), "debris");

        var outcome = await RestoreAsync(driver, game, archive);

        AssertRestored(outcome);
        Assert.True(
            !Directory.Exists(staleTmp)
            || outcome.Warnings.Any(w => w.Kind == RestoreWarningKind.LeftoverFolder && SamePath(w.Path, staleTmp)),
            "The stale staging folder is neither gone nor reported.");
        Assert.True(Directory.Exists(staleOld));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-021")]
    [Trait("Slice", "Restore")]
    public async Task CleanStaleRestoreTemp_is_scoped_to_this_games_own_leftover_siblings()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithSaveFile(world);
        var archive = await BackUpAsync(driver, game);

        // Its leaf name is "other-game", not "test-game": a sweep by name must not reach it.
        var unrelatedSibling = Path.Combine(Path.GetDirectoryName(game.SaveDir)!, $"other-game{TmpMarker}{Guid.NewGuid():N}");
        Directory.CreateDirectory(unrelatedSibling);
        File.WriteAllText(Path.Combine(unrelatedSibling, "keep.dat"), "keep-me");

        var outcome = await RestoreAsync(driver, game, archive);

        AssertRestored(outcome);
        Assert.True(Directory.Exists(unrelatedSibling));
        Assert.Equal("keep-me", File.ReadAllText(Path.Combine(unrelatedSibling, "keep.dat")));
    }

    // Housekeeping the user never knew about is not an event they can act on: a swept leftover adds no
    // warning, and a success names neither the sweep nor any stored path. v1 asserted this on the message
    // text; the neutral outcome has no message, so it is held as "no warning for a folder that is gone and
    // nothing named". A leftover that is still there may be reported (RST-10).
    [Fact]
    [Trait("Behavior", "BHV-RESTORE-022")]
    [Trait("Slice", "Restore")]
    public async Task A_successful_restores_message_never_mentions_the_stale_temp_sweep()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithSaveFile(world);
        var archive = await BackUpAsync(driver, game);
        Directory.CreateDirectory($"{game.SaveDir}{TmpMarker}{Guid.NewGuid():N}");

        var outcome = await RestoreAsync(driver, game, archive);

        AssertRestored(outcome);
        Assert.Null(outcome.Subject);
        Assert.Null(outcome.Detail);
        Assert.DoesNotContain(
            outcome.Warnings,
            w => w.Kind == RestoreWarningKind.LeftoverFolder && !Directory.Exists(w.Path));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-023")]
    [Trait("Slice", "Restore")]
    public async Task CleanStaleRestoreTemp_is_best_effort_and_a_restore_still_succeeds_with_an_undeletable_leftover()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        if (Capabilities.DenyAcl(world.Root.Path) is { } why)
            Assert.Skip(why);
        var game = WithSaveFile(world);
        var archive = await BackUpAsync(driver, game);
        var undeletableStale = $"{game.SaveDir}{TmpMarker}{Guid.NewGuid():N}";
        Directory.CreateDirectory(undeletableStale);
        File.WriteAllText(Path.Combine(undeletableStale, "debris.dat"), "debris");
        LayoutGenerator.DenyRead(undeletableStale);

        var outcome = await RestoreAsync(driver, game, archive);

        AssertRestored(outcome);
    }

    // ------------------------------------------------------------------ the three progress steps

    // The boundary between extraction and swap is only observable inside the engine, so the steps are
    // reported by it, once each and in order; a caller's guess would be invented progress.
    [Fact]
    [Trait("Behavior", "BHV-RESTORE-024")]
    [Trait("Slice", "Restore")]
    public async Task A_restore_reports_its_three_steps_in_order_and_exactly_once_each()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithSaveFile(world);
        var archive = await BackUpAsync(driver, game);
        var steps = new RecordingProgress<int>();

        var outcome = await RestoreAsync(driver, game, archive, progress: steps);

        AssertRestored(outcome);
        Assert.Equal([1, 2, 3], steps.Values);
    }

    // OD13: v1 asked after its safety backup, so a declined restore had already reported step 1. v2 asks
    // before any stage begins, so a declined restore reports no step at all.
    [Fact]
    [Trait("Behavior", "BHV-RESTORE-025")]
    [Trait("Slice", "Restore")]
    [Trait("Decision", "OD13")]
    public async Task A_restore_cancelled_at_the_confirmation_reports_step_one_and_no_further_step()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithSaveFile(world);
        var archive = await BackUpAsync(driver, game);
        var steps = new RecordingProgress<int>();

        var outcome = await RestoreAsync(driver, game, archive, _ => false, steps);

        Assert.Equal(OutcomeKind.Declined, outcome.Kind);
        Assert.False(Assert.Single(outcome.Prompts).Answer);
        Assert.Empty(steps.Values);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-026")]
    [Trait("Slice", "Restore")]
    public async Task A_restore_whose_safety_backup_fails_reports_step_one_and_no_further_step()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        if (Capabilities.DenyAcl(world.Root.Path) is { } why)
            Assert.Skip(why);
        var game = WithSaveFile(world);
        var archive = await BackUpAsync(driver, game);
        // v2 reuses an unchanged archive as the safety copy (OD8). Deny-read on the archive folder then
        // fails the post-copy re-inspect as ArchiveUnreadable. A write here forces EnsureBackup to create
        // a new file, so the deny hits the safety copy the way this row names.
        world.WriteFile(Path.Combine("saves", GameId, "save.dat"), "changed");
        var snapshot = Snapshot(game.SaveDir);

        // Deny create, not read: the inspector must still open the existing archive, but EnsureBackup
        // must not be able to write a new safety copy (DenyRead made v2 fail re-inspect as ArchiveUnreadable).
        LayoutGenerator.DenyCreate(game.ArchiveDir);
        var steps = new RecordingProgress<int>();

        var outcome = await RestoreAsync(driver, game, archive, progress: steps);

        AssertFailed(outcome, RestoreFailureCode.SafetyBackupFailed);
        Assert.Equal([1], steps.Values);
        Assert.Equal(snapshot, Snapshot(game.SaveDir));
    }

    // An empty save folder owes no safety backup, but the stage is still walked.
    [Fact]
    [Trait("Behavior", "BHV-RESTORE-027")]
    [Trait("Slice", "Restore")]
    public async Task A_restore_that_needs_no_safety_backup_still_reports_all_three_steps()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithSaveFile(world);
        var archive = await BackUpAsync(driver, game);
        Directory.Delete(game.SaveDir, recursive: true);
        Directory.CreateDirectory(game.SaveDir);
        var steps = new RecordingProgress<int>();

        var outcome = await RestoreAsync(driver, game, archive, progress: steps);

        AssertRestored(outcome);
        Assert.Equal([1, 2, 3], steps.Values);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-028")]
    [Trait("Slice", "Restore")]
    public async Task A_restore_given_no_progress_object_behaves_exactly_as_before()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithSaveFile(world);
        var archive = await BackUpAsync(driver, game);
        File.WriteAllText(Path.Combine(game.SaveDir, "save.dat"), "mutated");

        var outcome = await driver.RestoreAsync(
            game.CatalogPath, GameId, archive, _ => true, progress: null, ct: TestContext.Current.CancellationToken);

        AssertRestored(outcome);
        Assert.Equal("payload", File.ReadAllText(Path.Combine(game.SaveDir, "save.dat")));
    }

    // ------------------------------------------------------------------ archive limits (untrusted input)

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-029")]
    [Trait("Slice", "Restore")]
    public async Task ExceedsArchiveLimits_is_false_for_a_normal_backup()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithSaveFile(world);
        var archive = await BackUpAsync(driver, game);

        var outcome = await RestoreAsync(driver, game, archive);

        AssertRestored(outcome);
        Assert.NotEqual(RestoreFailureCode.ArchiveTooLarge, outcome.Failure);
    }

    // The cap is on the number of files the archive declares. Asserted end to end: an archive over it is
    // refused before extraction, the saves are untouched and no staging folder appears. (v1 tested its
    // internal helper with a cap of two; the cap the user meets is the SPEC number.)
    [Fact]
    [Trait("Behavior", "BHV-RESTORE-030")]
    [Trait("Slice", "Restore")]
    public async Task ExceedsArchiveLimits_trips_when_entry_count_exceeds_the_cap()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithSaveFile(world);
        Directory.CreateDirectory(game.ArchiveDir);
        var archive = Path.Combine(game.ArchiveDir, "2026-12-08_100341.zip");
        WriteArchiveWithEntries(archive, MaxEntries + 1);
        var snapshot = Snapshot(game.SaveDir);

        var outcome = await RestoreAsync(driver, game, archive);

        AssertFailed(outcome, RestoreFailureCode.ArchiveTooLarge);
        Assert.Equal(DisplayName, outcome.Subject);
        Assert.Equal(snapshot, Snapshot(game.SaveDir));
        AssertNothingBesideTheSaveFolder(game.SaveDir);
    }

    // The cap is on the uncompressed size the archive declares, read from its central directory, so a
    // few bytes on disk can claim more than 32 GB. Nine entries of just under 4 GiB declare 33.75 GiB.
    [Fact]
    [Trait("Behavior", "BHV-RESTORE-031")]
    [Trait("Slice", "Restore")]
    public async Task ExceedsArchiveLimits_trips_when_uncompressed_size_exceeds_the_cap()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = WithSaveFile(world);
        Directory.CreateDirectory(game.ArchiveDir);
        var archive = Path.Combine(game.ArchiveDir, "2026-12-08_100341.zip");
        WriteArchiveDeclaring(archive, entries: 9, DeclaredBytesPerEntry);
        var snapshot = Snapshot(game.SaveDir);

        var outcome = await RestoreAsync(driver, game, archive);

        AssertFailed(outcome, RestoreFailureCode.ArchiveTooLarge);
        Assert.Equal(DisplayName, outcome.Subject);
        Assert.Equal(snapshot, Snapshot(game.SaveDir));
        AssertNothingBesideTheSaveFolder(game.SaveDir);
    }

    // ------------------------------------------------------------------ layouts restore refuses

    // Every layout restore refuses is pinned by a test that checks nothing was deleted: the archive, the
    // other archives and the save files all survive, no question is asked and no folder is created.
    [Fact]
    [Trait("Behavior", "BHV-RESTORE-032")]
    [Trait("Slice", "Restore")]
    public async Task A_refused_restore_with_the_backup_folder_inside_the_save_folder_deletes_nothing()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var saveDir = world.SaveDir(GameId);
        var backupRoot = Path.Combine(saveDir, "Backups");
        world.WriteFile(Path.Combine("saves", GameId, "save.dat"), "payload");
        var archive = SeedFixtureArchive(Path.Combine(backupRoot, GameId));
        var catalog = world.WriteCatalog(backupRoot, (GameId, DisplayName, saveDir));

        await AssertRefusedAsync(driver, world, catalog, GameId, archive);

        Assert.Single(ArchiveInspector.ArchivesIn(Path.Combine(backupRoot, GameId)));
        Assert.Equal("payload", File.ReadAllText(Path.Combine(saveDir, "save.dat")));
        Assert.True(Directory.Exists(backupRoot));
        AssertNothingBesideTheSaveFolder(saveDir);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-033")]
    [Trait("Slice", "Restore")]
    public async Task Restore_is_refused_when_the_backup_folder_is_the_save_folder_and_every_archive_survives()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var saveDir = world.SaveDir(GameId);
        world.WriteFile(Path.Combine("saves", GameId, "save.dat"), "payload");
        var archive = SeedFixtureArchive(Path.Combine(saveDir, GameId));
        var catalog = world.WriteCatalog(saveDir, (GameId, DisplayName, saveDir));

        await AssertRefusedAsync(driver, world, catalog, GameId, archive);

        Assert.Single(ArchiveInspector.ArchivesIn(Path.Combine(saveDir, GameId)));
        Assert.Equal("payload", File.ReadAllText(Path.Combine(saveDir, "save.dat")));
    }

    // A save folder equal to the game's own archive folder (<backupRoot>/<id>) would be replaced, with every
    // archive of the game inside it, by the rename-aside-and-delete restore performs.
    [Fact]
    [Trait("Behavior", "BHV-RESTORE-034")]
    [Trait("Slice", "Restore")]
    public async Task Restore_is_refused_when_the_save_folder_is_the_games_own_archive_folder_and_every_archive_survives()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var saveDir = world.Root.Combine("b2", "x");
        var backupRoot = world.Root.Combine("b2");
        world.WriteFile(Path.Combine("b2", "x", "a.dat"), "payload");
        var archive = SeedFixtureArchive(saveDir);
        var catalog = world.WriteCatalog(backupRoot, ("x", "X", saveDir));

        await AssertRefusedAsync(driver, world, catalog, "x", archive);

        Assert.Single(ArchiveInspector.ArchivesIn(saveDir));
        Assert.Equal("payload", File.ReadAllText(Path.Combine(saveDir, "a.dat")));
    }

    // A save folder that is ANOTHER game's archive folder (<backupRoot>/<otherId>) holds that game's
    // archives; restore would delete them with the folder, so it is refused too.
    [Fact]
    [Trait("Behavior", "BHV-RESTORE-035")]
    [Trait("Slice", "Restore")]
    public async Task Restore_is_refused_when_the_save_folder_is_another_games_archive_folder()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var backupRoot = world.Root.Combine("b5");
        var otherArchiveDir = Path.Combine(backupRoot, "other");
        var otherArchive = world.WriteFile(Path.Combine("b5", "other", "2026-01-01_120000.zip"), "not a real archive");
        world.WriteFile(Path.Combine("b5", "other", "a.dat"), "payload");
        var archive = SeedFixtureArchive(Path.Combine(backupRoot, "mine"));
        var catalog = world.WriteCatalog(backupRoot, ("mine", "Mine", otherArchiveDir));

        await AssertRefusedAsync(driver, world, catalog, "mine", archive);

        Assert.True(File.Exists(otherArchive));
    }

    // OD1: v1 restored into these two layouts and handed back every subfolder, because the archives lay
    // outside the folder it replaced. v2 refuses a save folder inside the backup folder, or inside its own
    // archive folder, before a backup and before a restore: nothing is asked and nothing changes. The
    // archive is a fixture, because the backup that v1 made to get one is itself refused.
    [Fact]
    [Trait("Behavior", "BHV-RESTORE-036")]
    [Trait("Slice", "Restore")]
    [Trait("Decision", "OD1")]
    public async Task A_save_folder_inside_the_backup_folder_round_trips_its_subfolders_through_restore()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var saveDir = world.Root.Combine("Documents", "My Games", "X");
        var backupRoot = world.Root.Combine("Documents");
        world.WriteFile(Path.Combine("Documents", "My Games", "X", "top.dat"), "payload");
        world.WriteFile(Path.Combine("Documents", "My Games", "X", "profiles", "p1.dat"), "profile-payload");
        var archive = SeedFixtureArchive(Path.Combine(backupRoot, "x-game"));
        var catalog = world.WriteCatalog(backupRoot, ("x-game", "X Game", saveDir));

        await AssertRefusedAsync(driver, world, catalog, "x-game", archive);

        Assert.Equal("profile-payload", File.ReadAllText(Path.Combine(saveDir, "profiles", "p1.dat")));
        Assert.Equal("payload", File.ReadAllText(Path.Combine(saveDir, "top.dat")));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-037")]
    [Trait("Slice", "Restore")]
    [Trait("Decision", "OD1")]
    public async Task A_save_folder_inside_its_own_archive_folder_round_trips_its_subfolders_through_restore()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var saveDir = world.Root.Combine("b3", "x", "saves");
        var backupRoot = world.Root.Combine("b3");
        world.WriteFile(Path.Combine("b3", "x", "saves", "a.dat"), "payload");
        world.WriteFile(Path.Combine("b3", "x", "saves", "sub", "b.dat"), "sub-payload");
        var archive = SeedFixtureArchive(Path.Combine(backupRoot, "x"));
        var catalog = world.WriteCatalog(backupRoot, ("x", "X", saveDir));

        await AssertRefusedAsync(driver, world, catalog, "x", archive);

        Assert.Equal("sub-payload", File.ReadAllText(Path.Combine(saveDir, "sub", "b.dat")));
        Assert.Equal("payload", File.ReadAllText(Path.Combine(saveDir, "a.dat")));
        Assert.Single(ArchiveInspector.ArchivesIn(Path.Combine(backupRoot, "x")));
    }

    // ------------------------------------------------------------------ two suspected v1 defects (OD17)

    // OD17: v1's HasAnyFile treats a subfolder that throws while it is listed as holding no file, so a save
    // folder whose only files sit in an unreadable subfolder can read as "nothing to protect". v1 then skips
    // the safety backup and goes on to swap the folder. v2 treats "access denied" as never "empty": the
    // restore stops before the swap and the saves, the unreadable subfolder and every archive are left as
    // they were. No v1 test covers this and v1 is not investigated, so the test is skipped there.
    [Fact]
    [Trait("Behavior", "BHV-RESTORE-040")]
    [Trait("Slice", "Restore")]
    [Trait("Decision", "OD17")]
    public async Task Restore_with_saves_only_in_an_unreadable_subfolder_stops_before_the_swap()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        if (Capabilities.DenyAcl(world.Root.Path) is { } why)
            Assert.Skip(why);
        var game = WithSaveFile(world);
        var archive = await BackUpAsync(driver, game);
        File.Delete(Path.Combine(game.SaveDir, "save.dat"));
        var denied = LayoutGenerator.DenyReadSubfolderOnly(game.SaveDir, "locked");
        var archivesBefore = ArchiveInspector.ArchivesIn(game.ArchiveDir);

        var outcome = await RestoreAsync(driver, game, archive);

        Assert.Equal(OutcomeKind.Failed, outcome.Kind);
        Assert.True(
            outcome.Failure is RestoreFailureCode.SafetyBackupIncomplete or RestoreFailureCode.SafetyBackupFailed,
            $"Expected the restore to stop for want of a safety copy but it failed with {outcome.Failure}.");

        // No swap: the folder still holds only the unreadable subfolder, nothing of the archive is in it,
        // and nothing was moved aside or staged beside it.
        Assert.Equal(["locked"], Directory.GetFileSystemEntries(game.SaveDir).Select(entry => Path.GetFileName(entry)).ToArray());
        Assert.False(File.Exists(Path.Combine(game.SaveDir, "save.dat")));
        Assert.True(Directory.Exists(denied));
        AssertNothingBesideTheSaveFolder(game.SaveDir);
        Assert.All(archivesBefore, existing => Assert.True(File.Exists(existing), $"'{existing}' was deleted."));
    }

    // OD17: v1 swaps by moving the save folder itself aside. When the save folder is a junction that moves
    // the link, and a plain folder takes its place, so the link is gone and its target keeps the old files.
    // v2 swaps at the resolved target: the link stays a link to the same target, and the target holds the
    // archive's files. No v1 test covers this and v1 is not investigated, so the test is skipped there.
    [Fact]
    [Trait("Behavior", "BHV-RESTORE-041")]
    [Trait("Slice", "Restore")]
    [Trait("Decision", "OD17")]
    public async Task Restore_into_a_save_folder_that_is_a_junction_replaces_the_target_and_keeps_the_link()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        if (Capabilities.Junction(world.Root.Path) is { } why)
            Assert.Skip(why);
        var game = WithSaveFile(world);
        var archive = await BackUpAsync(driver, game);

        // The save folder becomes a junction to a target that holds other files.
        Directory.Delete(game.SaveDir, recursive: true);
        var target = world.Root.Combine("real-saves");
        Directory.CreateDirectory(target);
        File.WriteAllText(Path.Combine(target, "mutated.dat"), "mutated");
        var link = LayoutGenerator.LinkedSaveFolder(world.Root, Path.Combine("saves", GameId), target, LinkKind.Junction);
        AssertSamePath(game.SaveDir, link);

        var outcome = await RestoreAsync(driver, game, archive);

        AssertRestored(outcome);
        var info = new DirectoryInfo(link);
        Assert.True(info.Attributes.HasFlag(FileAttributes.ReparsePoint), "The save folder is no longer a link.");
        Assert.NotNull(info.LinkTarget);
        AssertSamePath(target, info.LinkTarget!.StartsWith(@"\??\", StringComparison.Ordinal) ? info.LinkTarget[4..] : info.LinkTarget);
        Assert.Equal("payload", File.ReadAllText(Path.Combine(target, "save.dat")));
        Assert.False(File.Exists(Path.Combine(target, "mutated.dat")));
        Assert.Equal("payload", File.ReadAllText(Path.Combine(link, "save.dat")));
        AssertNothingBesideTheSaveFolder(link);

        // What the target held before the swap is protected by the safety copy the result names.
        var safety = outcome.SafetyArchivePath;
        Assert.NotNull(safety);
        AssertEntries(safety, "mutated.dat");
    }

    // ------------------------------------------------------------------ the limits at their edge

    // An archive at the entry cap is not refused for its size. The question is declined so nothing is
    // extracted: 100,000 files restored for real would only slow the suite down, and the edge is the point.
    [Fact]
    [Trait("Behavior", "BHV-RESTORE-038")]
    [Trait("Slice", "Restore")]
    public async Task An_archive_with_exactly_the_entry_cap_is_not_refused_as_too_large()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = NewGame(world);
        Directory.CreateDirectory(game.ArchiveDir);
        var archive = Path.Combine(game.ArchiveDir, "2026-12-08_100341.zip");
        WriteArchiveWithEntries(archive, MaxEntries);

        var outcome = await RestoreAsync(driver, game, archive, _ => false);

        Assert.Equal(OutcomeKind.Declined, outcome.Kind);
        Assert.NotEqual(RestoreFailureCode.ArchiveTooLarge, outcome.Failure);
    }

    // Eight entries of just under 4 GiB declare 30 GiB, under the cap, so the size alone does not refuse
    // the restore. Declined for the same reason as above.
    [Fact]
    [Trait("Behavior", "BHV-RESTORE-039")]
    [Trait("Slice", "Restore")]
    public async Task An_archive_declaring_just_under_the_size_cap_is_not_refused_as_too_large()
    {
        var driver = CreateDriver();
        using var world = TestWorld.Create();
        var game = NewGame(world);
        Directory.CreateDirectory(game.ArchiveDir);
        var archive = Path.Combine(game.ArchiveDir, "2026-12-08_100341.zip");
        WriteArchiveDeclaring(archive, entries: 8, DeclaredBytesPerEntry);

        var outcome = await RestoreAsync(driver, game, archive, _ => false);

        Assert.Equal(OutcomeKind.Declined, outcome.Kind);
        Assert.NotEqual(RestoreFailureCode.ArchiveTooLarge, outcome.Failure);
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
    // Every test makes its own engine over its own world, and xUnit runs the test classes side by side. Restores in two such
    // engines must not see each other's bookkeeping: a journal one restore writes and deletes is no reason for the other to fail.
    [Fact]
    [Trait("Behavior", "BHV-RESTORE-154")]
    [Trait("Slice", "Restore")]
    public async Task Restores_in_separate_engines_running_side_by_side_all_succeed()
    {
        async Task<RestoreOutcome> OneAsync()
        {
            var driver = CreateDriver();
            using var world = TestWorld.Create();
            var game = WithSaveFile(world);
            var archive = await BackUpAsync(driver, game);
            File.WriteAllText(Path.Combine(game.SaveDir, "save.dat"), "mutated");
            RestoreOutcome last = await RestoreAsync(driver, game, archive);
            for (int round = 0; round < 4 && last.Kind == OutcomeKind.Restored; round++)
            {
                last = await RestoreAsync(driver, game, archive);
            }

            return last;
        }

        RestoreOutcome[] outcomes = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => Task.Run(OneAsync, TestContext.Current.CancellationToken)));

        Assert.All(outcomes, AssertRestored);
    }

    private static Setup WithSaveFile(TestWorld world)
    {
        var game = NewGame(world);
        world.WriteFile(Path.Combine("saves", GameId, "save.dat"), "payload");
        return game;
    }

    /// <summary>A game whose save folder holds <c>save.dat</c> and <c>nested/inner.dat</c>, so a test can pin the folder structure.</summary>
    private static Setup WithNestedSaves(TestWorld world)
    {
        var game = WithSaveFile(world);
        world.WriteFile(Path.Combine("saves", GameId, "nested", "inner.dat"), "nested-payload");
        return game;
    }

    /// <summary>
    /// Writes the archive a restore will restore. Always a new archive (<c>AllowReuse: false</c>) so the
    /// helper stays independent of OD8, and always through the driver, so the archive is one this engine
    /// wrote itself.
    /// </summary>
    private static async Task<string> BackUpAsync(IEngineDriver driver, Setup game)
    {
        var outcome = await driver.BackupAsync(
            game.CatalogPath, GameId, new BackupRequest(AllowReuse: false), ct: TestContext.Current.CancellationToken);
        Assert.True(
            outcome.Kind is OutcomeKind.Created or OutcomeKind.Partial,
            $"The set-up backup ended {outcome.Kind} ({outcome.Failure}).");
        return outcome.ArchivePath!;
    }

    /// <summary>Restores through the driver, answering the question with <paramref name="confirm"/> (default yes).</summary>
    private static Task<RestoreOutcome> RestoreAsync(
        IEngineDriver driver,
        Setup game,
        string archive,
        Func<PromptInfo, bool>? confirm = null,
        IProgress<int>? progress = null,
        string? catalogPath = null) =>
        driver.RestoreAsync(
            catalogPath ?? game.CatalogPath,
            GameId,
            archive,
            confirm ?? (_ => true),
            progress,
            TestContext.Current.CancellationToken);

    /// <summary>The path of a static archive the v1 engine wrote, copied beside the test assembly.</summary>
    private static string FixtureArchive(string name) =>
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "archives", "v1", name);

    /// <summary>
    /// Copies <c>plain.zip</c> into <paramref name="archiveDir"/> under the name v1 gave it, for a layout
    /// in which this engine would refuse to write the backup it needs.
    /// </summary>
    private static string SeedFixtureArchive(string archiveDir)
    {
        Directory.CreateDirectory(archiveDir);
        var path = Path.Combine(archiveDir, "2026-12-08_100341.zip");
        File.Copy(FixtureArchive("plain.zip"), path);
        return path;
    }

    /// <summary>Two paths name the same file, whatever their slash style or letter case.</summary>
    private static bool SamePath(string? left, string? right) =>
        left is not null
        && right is not null
        && string.Equals(Path.GetFullPath(left), Path.GetFullPath(right), StringComparison.OrdinalIgnoreCase);

    private static void AssertSamePath(string? expected, string? actual)
    {
        Assert.NotNull(expected);
        Assert.NotNull(actual);
        Assert.Equal(Path.GetFullPath(expected), Path.GetFullPath(actual), ignoreCase: true);
    }

    /// <summary>Compares lists of paths by what they name, whatever their slash style or letter case.</summary>
    private static readonly IEqualityComparer<string> PathComparer = new SamePathComparer();

    private sealed class SamePathComparer : IEqualityComparer<string>
    {
        public bool Equals(string? x, string? y) => SamePath(x, y);

        public int GetHashCode(string value) => StringComparer.OrdinalIgnoreCase.GetHashCode(Path.GetFullPath(value));
    }

    /// <summary>Every file below <paramref name="dir"/> with a hash of its bytes, so "unchanged" is one comparison.</summary>
    private static Dictionary<string, string> Snapshot(string dir) =>
        Directory.GetFiles(dir, "*", SearchOption.AllDirectories)
            .ToDictionary(
                file => Path.GetRelativePath(dir, file).Replace(Path.DirectorySeparatorChar, '/'),
                file => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))),
                StringComparer.Ordinal);

    /// <summary>The folders beside the save folder, which is where a restore keeps its staging and its old copy.</summary>
    private static List<string> SiblingFolders(string saveDir) =>
        Directory.GetDirectories(Path.GetDirectoryName(saveDir)!)
            .Where(dir => !SamePath(dir, saveDir))
            .ToList();

    /// <summary>A finished or failed restore leaves nothing beside the save folder.</summary>
    private static void AssertNothingBesideTheSaveFolder(string saveDir) =>
        Assert.Empty(SiblingFolders(saveDir));

    /// <summary>Succeeds only for a restore that replaced the saves, and says what happened otherwise.</summary>
    private static void AssertRestored(RestoreOutcome outcome) =>
        Assert.True(
            outcome.Kind == OutcomeKind.Restored,
            $"Expected a restored save folder but the restore ended {outcome.Kind} ({outcome.Failure}: {outcome.Detail}).");

    /// <summary>The restore failed with <paramref name="code"/>; any other ending, a declined one included, is a different result.</summary>
    private static void AssertFailed(RestoreOutcome outcome, RestoreFailureCode code)
    {
        Assert.Equal(OutcomeKind.Failed, outcome.Kind);
        Assert.Equal(code, outcome.Failure);
    }

    /// <summary>The archive holds exactly these file entries, in any order, ignoring a <c>.savegamebunker/</c> folder.</summary>
    private static void AssertEntries(string archive, params string[] expected)
    {
        var actual = ArchiveInspector.EntryNames(archive);
        Assert.True(
            actual.SetEquals(expected),
            $"Expected entries [{string.Join(", ", expected.Order())}] but the archive holds [{string.Join(", ", actual.Order())}].");
    }

    /// <summary>Every file and folder below the world's root, sorted, so "created nothing" is a comparison of two lists.</summary>
    private static List<string> Entries(TestWorld world) =>
        Directory.GetFileSystemEntries(world.Root.Path, "*", SearchOption.AllDirectories)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();

    /// <summary>Every file below the world's root with its bytes, keyed by path relative to the root.</summary>
    private static Dictionary<string, byte[]> SnapshotFiles(TestWorld world) =>
        Directory.GetFiles(world.Root.Path, "*", SearchOption.AllDirectories)
            .ToDictionary(
                path => Path.GetRelativePath(world.Root.Path, path),
                File.ReadAllBytes,
                StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The restore is refused as an overlap: failed with <see cref="RestoreFailureCode.LayoutOverlap"/>
    /// (never declined, never cancelled), no question asked, and every file and folder below the root is
    /// exactly as it was, byte for byte, the archive included.
    /// </summary>
    private static async Task AssertRefusedAsync(
        IEngineDriver driver, TestWorld world, string catalogPath, string gameId, string archive)
    {
        var filesBefore = SnapshotFiles(world);
        var entriesBefore = Entries(world);

        var outcome = await driver.RestoreAsync(
            catalogPath, gameId, archive, _ => true, ct: TestContext.Current.CancellationToken);

        AssertFailed(outcome, RestoreFailureCode.LayoutOverlap);
        Assert.Empty(outcome.Prompts);
        Assert.Equal(entriesBefore, Entries(world));
        var filesAfter = SnapshotFiles(world);
        foreach (var (path, bytes) in filesBefore)
            Assert.True(bytes.AsSpan().SequenceEqual(filesAfter[path]), $"'{path}' changed during a refused restore.");
        Assert.True(File.Exists(archive));
    }

    /// <summary>An archive of <paramref name="count"/> empty files, written straight to disk.</summary>
    private static void WriteArchiveWithEntries(string path, int count)
    {
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        for (var index = 0; index < count; index++)
            zip.CreateEntry($"f{index}.dat");
    }

    /// <summary>
    /// A well-formed archive whose central directory declares <paramref name="entries"/> stored files of
    /// <paramref name="declaredBytes"/> each and holds none of their data. A zip bomb is exactly such a
    /// claim, and the declared sizes are all a limit check may trust before it extracts. Sizes stay below
    /// 4 GiB so no ZIP64 record is needed.
    /// </summary>
    private static void WriteArchiveDeclaring(string path, int entries, uint declaredBytes)
    {
        using var stream = File.Create(path);
        using var writer = new BinaryWriter(stream, Encoding.ASCII);
        var offsets = new List<uint>();
        for (var index = 0; index < entries; index++)
        {
            offsets.Add((uint)stream.Position);
            var name = Encoding.ASCII.GetBytes($"big{index}.dat");
            writer.Write(0x04034b50u);          // local file header
            writer.Write((ushort)10);           // version needed
            writer.Write((ushort)0);            // flags
            writer.Write((ushort)0);            // stored
            writer.Write((ushort)0);            // time
            writer.Write((ushort)0x21);         // date
            writer.Write(0u);                   // crc-32
            writer.Write(0u);                   // compressed size
            writer.Write(0u);                   // uncompressed size
            writer.Write((ushort)name.Length);
            writer.Write((ushort)0);            // extra length
            writer.Write(name);
        }

        var directoryStart = (uint)stream.Position;
        for (var index = 0; index < entries; index++)
        {
            var name = Encoding.ASCII.GetBytes($"big{index}.dat");
            writer.Write(0x02014b50u);          // central directory header
            writer.Write((ushort)20);           // version made by
            writer.Write((ushort)10);           // version needed
            writer.Write((ushort)0);            // flags
            writer.Write((ushort)0);            // stored
            writer.Write((ushort)0);            // time
            writer.Write((ushort)0x21);         // date
            writer.Write(0u);                   // crc-32
            writer.Write(declaredBytes);        // compressed size
            writer.Write(declaredBytes);        // uncompressed size
            writer.Write((ushort)name.Length);
            writer.Write((ushort)0);            // extra length
            writer.Write((ushort)0);            // comment length
            writer.Write((ushort)0);            // disk number
            writer.Write((ushort)0);            // internal attributes
            writer.Write(0u);                   // external attributes
            writer.Write(offsets[index]);
            writer.Write(name);
        }

        var directorySize = (uint)stream.Position - directoryStart;
        writer.Write(0x06054b50u);              // end of central directory
        writer.Write((ushort)0);
        writer.Write((ushort)0);
        writer.Write((ushort)entries);
        writer.Write((ushort)entries);
        writer.Write(directorySize);
        writer.Write(directoryStart);
        writer.Write((ushort)0);
    }
}
