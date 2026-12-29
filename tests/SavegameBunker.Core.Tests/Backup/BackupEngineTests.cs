using System.Globalization;
using System.IO.Compression;
using Microsoft.Extensions.Time.Testing;
using SavegameBunker.Acceptance.World;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Progress;
using SavegameBunker.Core.Tests.Catalog;
using SavegameBunker.Core.Tests.Faults;

namespace SavegameBunker.Core.Tests.Backup;

/// <summary>
/// A scratch world for the engine tests: a catalog with one or two games, their save folders, a backup root
/// that is never created for the test, and a fake clock that starts at 2026-12-11 08:00:00 UTC, which is also
/// local time on the fake provider, so archive names are deterministic.
/// </summary>
internal sealed class BackupWorld : IDisposable
{
    public const string Game = "alpha";

    private readonly CatalogWorld _catalog = new();

    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 12, 11, 8, 0, 0, TimeSpan.Zero));

    public string BackupFolder => _catalog.BackupFolder;

    public string CatalogPath => _catalog.CatalogPath;

    public string SaveFolder(string id = Game) => _catalog.SaveFolder(id);

    public string ArchiveFolder(string id = Game) => Path.Combine(BackupFolder, id);

    public string Combine(params string[] parts) => _catalog.Combine(parts);

    public EngineServices Engine(IFileOperations? files = null) => _catalog.Engine(files, Clock);

    /// <summary>Writes the standard catalog for <paramref name="ids"/> and loads it, through a clean engine so a faulty file seam never sees the load.</summary>
    public Task<CatalogLoad> LoadAsync(params string[] ids) =>
        LoadTextAsync(_catalog.Standard(ids.Length == 0 ? [Game] : ids));

    /// <summary>Writes <paramref name="text"/> as the catalog and loads it.</summary>
    public async Task<CatalogLoad> LoadTextAsync(string text)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await _catalog.WriteAsync(text, ct);
        return (await Engine().Catalog.OpenAsync(_catalog.CatalogPath, ct)).Current;
    }

    /// <summary>A one-game catalog text with the given backup root (omitted when null) and save folder template.</summary>
    public static string CatalogText(string? backupRoot, string saveTemplate)
    {
        string root = backupRoot is null ? string.Empty : $"\"backupRoot\": \"{CatalogWorld.Slash(backupRoot)}\",";
        return "{ " + root + $" \"games\": [ {{ \"id\": \"{Game}\", \"displayName\": \"{Game}\", \"saveDirTemplate\": \"{CatalogWorld.Slash(saveTemplate)}\" }} ] }}";
    }

    public string WriteSave(string relative, string content = "payload", string id = Game)
    {
        string path = Path.Combine(SaveFolder(id), relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return path;
    }

    // Synchronous on purpose: test bodies are async, and a plain helper keeps the arrange steps short.
    public static void Put(string path, string content) => File.WriteAllText(path, content);

    public static void PutBytes(string path, byte[] content) => File.WriteAllBytes(path, content);

    public static Task<EnsureBackupResult> BackupAsync(
        EngineServices engine,
        CatalogLoad load,
        string id = Game,
        EnsureBackupOptions? options = null,
        IProgress<OperationProgress>? progress = null,
        CancellationToken ct = default) =>
        engine.Backup.EnsureBackupAsync(
            new EnsureBackupRequest(load, GameId.Create(id)!, options ?? EnsureBackupOptions.ForBackupAnyway, new OperationId(1)),
            progress,
            ct);

    /// <summary>
    /// What 1.0.2 writes after it restored <paramref name="v2Archive"/> and the game then wrote <paramref name="touched"/> again
    /// with the same bytes (D-04): no folder entry, the old list of files, every file equal to that list by content, and only one
    /// save newer than the list. The saves must all be at the top of the save folder, so that the order stays the one of 1.0.2.
    /// Returns the path of the new archive, beside the old one.
    /// </summary>
    public static string V1BackupOfARewrittenSave(string v2Archive, string touched)
    {
        using ZipArchive source = ZipFile.OpenRead(v2Archive);
        DateTimeOffset later = source.GetEntry(".savegamebunker/manifest.json")!.LastWriteTime.AddHours(1);
        string name = later.DateTime.AddHours(1).ToString("yyyy-MM-dd_HHmmss", CultureInfo.InvariantCulture) + ".zip";
        string target = Path.Combine(Path.GetDirectoryName(v2Archive)!, name);
        using ZipArchive copy = ZipFile.Open(target, ZipArchiveMode.Create);
        foreach (ZipArchiveEntry entry in source.Entries)
        {
            ZipArchiveEntry written = copy.CreateEntry(entry.FullName, CompressionLevel.Optimal);
            written.LastWriteTime = entry.FullName == touched ? later : entry.LastWriteTime;
            using Stream from = entry.Open();
            using Stream to = written.Open();
            from.CopyTo(to);
        }

        return target;
    }

    public void Dispose() => _catalog.Dispose();
}

/// <summary>
/// The create path of <see cref="BackupEngine"/> (BAK-03, BAK-05, BAK-08): every outcome of the C4 union
/// except Reused, the collision ladder, the stale-file sweep and the order that makes "no partial archive, no
/// replaced archive" true. The crash harness is in <see cref="BackupEngineFaultTests"/>.
/// </summary>
public sealed class BackupEngineTests : IDisposable
{
    private readonly BackupWorld _world = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _world.Dispose();

    private static void RequireWindowsLock()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("platform: file-lock an exclusive handle blocks other opens only on Windows");
        }
    }

    private async Task<(EngineServices Engine, CatalogLoad Load)> StartAsync(params string[] ids) =>
        (_world.Engine(), await _world.LoadAsync(ids));

    private static string[] Entries(string archive)
    {
        using ZipArchive zip = ZipFile.OpenRead(archive);
        return [.. zip.Entries.Select(entry => entry.FullName).Order(StringComparer.Ordinal)];
    }

    private async Task<bool> VerifiesAsync(string archive)
    {
        PhysicalFileOperations files = new(_world.Clock);
        return (await new ArchiveVerifier(files, _world.Clock).VerifyAsync(archive, null, Ct)).IsSuccess;
    }

    // ------------------------------------------------------------------ Created and Partial

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-280")]
    public async Task A_backup_writes_a_verified_complete_archive_with_a_plain_name_the_store_lists_and_no_note()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        _world.WriteSave("slot.dat");
        _world.WriteSave("nested/deep.dat", "deep");

        EnsureBackupCreated created = Assert.IsType<EnsureBackupCreated>(await BackupWorld.BackupAsync(engine, load, ct: Ct));

        Assert.Equal("2026-12-11_080000.zip", created.Archive.Name.FileName);
        Assert.Equal(ArchiveKind.Complete, created.Archive.Name.Kind);
        Assert.False(created.Archive.Name.IsLegacySafetyCopy);
        Assert.Empty(created.Notes);
        Assert.True(await VerifiesAsync(created.Archive.FullPath));
        StoredArchive stored = Assert.Single(engine.Archives.List(_world.BackupFolder, created.Archive.Game).Archives);
        Assert.Equal(created.Archive.FullPath, stored.FullPath);
        Manifest manifest = (await engine.Archives.ReadManifestAsync(stored, Ct)).Value!;
        Assert.True(manifest.IsComplete);
        Assert.Equal(["nested/deep.dat", "slot.dat"], manifest.Files.Select(file => file.Path));
        Assert.Empty(Directory.GetFiles(_world.ArchiveFolder(), "*.tmp"));
    }

    [Theory]
    [Trait("Behavior", "BHV-BACKUP-362")]
    [InlineData(2, 1, 8L, false)]
    [InlineData(1, 1, 8L, true)]
    [InlineData(2, 0, 8L, true)]
    [InlineData(2, 1, 7L, true)]
    public async Task A_backup_over_a_restore_limit_is_written_and_verified_and_its_result_says_so(int files, int emptyFolders, long bytes, bool over)
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        _world.WriteSave("a.sav", "aaaa");
        _world.WriteSave("b.sav", "bbbb");
        Directory.CreateDirectory(Path.Combine(_world.SaveFolder(), "empty"));
        RestoreLimits limits = new(files, emptyFolders, bytes);
        ((BackupEngine)engine.Backup).Limits = limits;

        EnsureBackupResult result = await BackupWorld.BackupAsync(engine, load, ct: Ct);

        EnsureBackupCreated created = Assert.IsType<EnsureBackupCreated>(result);
        Assert.True(await VerifiesAsync(created.Archive.FullPath));
        Assert.Equal(over ? limits : null, result.OverRestoreLimits);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-362")]
    public async Task An_unchanged_game_and_a_partial_backup_over_a_restore_limit_say_so_too()
    {
        RequireWindowsLock();
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        _world.WriteSave("a.sav");
        _world.WriteSave("b.sav");
        RestoreLimits limits = new(1, 100, 1000);
        ((BackupEngine)engine.Backup).Limits = limits;
        await BackupWorld.BackupAsync(engine, load, ct: Ct);

        EnsureBackupResult again = await BackupWorld.BackupAsync(engine, load, options: EnsureBackupOptions.ForBackupButton, ct: Ct);

        Assert.IsType<EnsureBackupReused>(again);
        Assert.Equal(limits, again.OverRestoreLimits);

        string held = _world.WriteSave("held.dat");
        EnsureBackupResult partial;
        using (FileStream hold = new(held, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            partial = await BackupWorld.BackupAsync(engine, load, ct: Ct);
        }

        Assert.IsType<EnsureBackupPartial>(partial);
        Assert.Equal(limits, partial.OverRestoreLimits);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-281")]
    public async Task A_file_another_process_holds_open_makes_a_partial_archive_that_names_it_and_leaves_no_staging_file()
    {
        RequireWindowsLock();
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        string held = _world.WriteSave("held.dat");
        _world.WriteSave("other.dat");

        EnsureBackupResult result;
        using (FileStream hold = new(held, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            result = await BackupWorld.BackupAsync(engine, load, ct: Ct);
        }

        EnsureBackupPartial partial = Assert.IsType<EnsureBackupPartial>(result);
        Assert.Equal("2026-12-11_080000-partial.zip", partial.Archive.Name.FileName);
        Assert.Equal(ArchiveKind.Partial, partial.Archive.Name.Kind);
        Assert.Equal(new UnreadablePath("held.dat", UnreadableReason.SharingViolation), Assert.Single(partial.Unreadable));
        Assert.True(await VerifiesAsync(partial.Archive.FullPath));
        Assert.Equal([partial.Archive.FullPath], Directory.GetFiles(_world.ArchiveFolder()));
    }

    // ------------------------------------------------------------------ NothingToProtect

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-282")]
    public async Task A_missing_save_folder_is_nothing_to_protect_and_the_backup_root_stays_untouched()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();

        EnsureBackupNothingToProtect nothing = Assert.IsType<EnsureBackupNothingToProtect>(await BackupWorld.BackupAsync(engine, load, ct: Ct));
        EnsureBackupResult again = await BackupWorld.BackupAsync(engine, load, ct: Ct);

        Assert.Equal(NothingToProtectReason.SaveFolderMissing, nothing.Reason);
        Assert.Empty(nothing.Notes);
        Assert.IsType<EnsureBackupNothingToProtect>(again);
        Assert.False(Directory.Exists(_world.BackupFolder));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Behavior", "BHV-BACKUP-283")]
    public async Task An_empty_save_folder_and_a_tree_of_empty_folders_are_nothing_to_protect_and_nothing_is_created(bool emptyTree)
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        Directory.CreateDirectory(emptyTree ? Path.Combine(_world.SaveFolder(), "a", "b") : _world.SaveFolder());

        EnsureBackupNothingToProtect nothing = Assert.IsType<EnsureBackupNothingToProtect>(await BackupWorld.BackupAsync(engine, load, ct: Ct));

        Assert.Equal(NothingToProtectReason.SaveFolderEmpty, nothing.Reason);
        Assert.False(Directory.Exists(_world.BackupFolder));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-284")]
    public async Task A_save_folder_holding_only_the_reserved_folder_is_empty_and_names_the_folder_it_left_out()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        _world.WriteSave(".savegamebunker/manifest.json", "{}");

        EnsureBackupNothingToProtect nothing = Assert.IsType<EnsureBackupNothingToProtect>(await BackupWorld.BackupAsync(engine, load, ct: Ct));

        Assert.Equal(NothingToProtectReason.SaveFolderEmpty, nothing.Reason);
        Assert.Equal(new BackupNote(BackupNoteKind.LeftOutFolder, ".savegamebunker"), Assert.Single(nothing.Notes));
        Assert.False(Directory.Exists(_world.BackupFolder));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-285")]
    public async Task A_reserved_folder_is_left_out_of_every_backup_and_each_archive_holds_only_its_own_manifest_in_it()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        _world.WriteSave("slot.dat");
        _world.WriteSave(".savegamebunker/manifest.json", "{ \"forged\": true }");
        _world.WriteSave(".savegamebunker/extra.dat", "stray");

        EnsureBackupCreated first = Assert.IsType<EnsureBackupCreated>(await BackupWorld.BackupAsync(engine, load, ct: Ct));
        EnsureBackupCreated second = Assert.IsType<EnsureBackupCreated>(await BackupWorld.BackupAsync(engine, load, ct: Ct));

        BackupNote note = new(BackupNoteKind.LeftOutFolder, ".savegamebunker");
        Assert.Equal(note, Assert.Single(first.Notes));
        Assert.Equal(note, Assert.Single(second.Notes));
        Assert.NotEqual(first.Archive.FullPath, second.Archive.FullPath);
        foreach (string archive in new[] { first.Archive.FullPath, second.Archive.FullPath })
        {
            Assert.Equal([".savegamebunker/manifest.json", "slot.dat"], Entries(archive));
            Assert.True(await VerifiesAsync(archive));
        }
    }

    // ------------------------------------------------------------------ names that differ only in normalization form

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-336")]
    public async Task Two_save_files_whose_names_differ_only_in_normalization_form_are_both_packed_and_the_archive_is_complete_and_verifies()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        string composed = _world.WriteSave("\u00e9.dat", "composed");
        string decomposed = _world.WriteSave("e\u0301.dat", "decomposed");
        if (Directory.GetFiles(_world.SaveFolder()).Length != 2)
        {
            Assert.Skip("platform: case-sensitive-fs this file system folds normalization forms, so one name cannot exist next to the other");
        }

        Assert.NotEqual(Path.GetFileName(composed), Path.GetFileName(decomposed));

        EnsureBackupCreated created = Assert.IsType<EnsureBackupCreated>(await BackupWorld.BackupAsync(engine, load, ct: Ct));

        Assert.Equal(ArchiveKind.Complete, created.Archive.Name.Kind);
        Assert.DoesNotContain("-partial", created.Archive.Name.FileName, StringComparison.Ordinal);
        Assert.Empty(created.Notes);
        Assert.Equal(["e\u0301.dat", "\u00e9.dat"], Entries(created.Archive.FullPath).Where(name => !name.StartsWith(".savegamebunker", StringComparison.Ordinal)));
        Assert.True(await VerifiesAsync(created.Archive.FullPath));
        StatusReport status = await engine.Status.CheckAsync(load, created.Archive.Game, null, Ct);
        Assert.Equal(StatusVerdictKind.UpToDate, status.Verdict.Kind);
    }

    // ------------------------------------------------------------------ a game that is not in the catalog

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-335")]
    public async Task A_game_that_is_not_in_the_catalog_fails_with_GameNotInCatalog_instead_of_throwing_and_creates_nothing()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        _world.WriteSave("slot.dat");

        EnsureBackupResult result = await BackupWorld.BackupAsync(engine, load, id: "no-longer-here", ct: Ct);

        EnsureBackupFailed failed = Assert.IsType<EnsureBackupFailed>(result);
        Assert.Equal(ErrorCode.GameNotInCatalog, failed.Error.Code);
        Assert.Equal("no-longer-here", Assert.Single(failed.Error.Arguments));
        Assert.False(Directory.Exists(_world.BackupFolder));
    }

    // ------------------------------------------------------------------ BAK-08: unreadable is never empty

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-286")]
    public async Task A_save_folder_that_cannot_be_listed_is_unreadable_and_never_nothing_to_protect()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        _world.WriteSave("slot.dat");

        EnsureBackupResult result;
        using (SnapshotWalkerTests.DenyRead(_world.SaveFolder()))
        {
            result = await BackupWorld.BackupAsync(engine, load, ct: Ct);
        }

        EnsureBackupFailed failed = Assert.IsType<EnsureBackupFailed>(result);
        Assert.Equal(ErrorCode.SaveFolderUnreadable, failed.Error.Code);
        Assert.Equal(".", Assert.Single(failed.Unreadable).RelativePath);
        Assert.False(Directory.Exists(_world.BackupFolder));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-286")]
    public async Task Files_that_sit_only_in_an_unreadable_subfolder_fail_as_all_unreadable_with_that_path()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        _world.WriteSave("locked/hidden.dat");

        EnsureBackupResult result;
        using (SnapshotWalkerTests.DenyRead(Path.Combine(_world.SaveFolder(), "locked")))
        {
            result = await BackupWorld.BackupAsync(engine, load, ct: Ct);
        }

        EnsureBackupFailed failed = Assert.IsType<EnsureBackupFailed>(result);
        Assert.Equal(ErrorCode.AllUnreadable, failed.Error.Code);
        Assert.Equal(_world.SaveFolder(), Path.GetFullPath(failed.Error.Arguments[0]), ignoreCase: true);
        Assert.Equal("locked", Assert.Single(failed.Unreadable).RelativePath);
        Assert.False(Directory.Exists(_world.BackupFolder));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-287")]
    public async Task When_every_file_is_held_open_the_backup_fails_as_all_unreadable_and_the_archive_folder_holds_nothing()
    {
        RequireWindowsLock();
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        string held = _world.WriteSave("only.dat");

        EnsureBackupResult result;
        using (FileStream hold = new(held, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            result = await BackupWorld.BackupAsync(engine, load, ct: Ct);
        }

        EnsureBackupFailed failed = Assert.IsType<EnsureBackupFailed>(result);
        Assert.Equal(ErrorCode.AllUnreadable, failed.Error.Code);
        Assert.Equal("only.dat", Assert.Single(failed.Unreadable).RelativePath);
        Assert.Empty(Directory.GetFileSystemEntries(_world.ArchiveFolder()));
    }

    // ------------------------------------------------------------------ CAT-03 before anything else

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-288")]
    public async Task A_save_folder_inside_the_backup_root_fails_before_any_write_sweep_or_progress()
    {
        // The save folder lies inside the game's own archive folder, and a stale staging file sits beside it.
        string saveFolder = Path.Combine(_world.ArchiveFolder(), "saves");
        Directory.CreateDirectory(saveFolder);
        BackupWorld.Put(Path.Combine(saveFolder, "slot.dat"), "payload");
        string stale = Path.Combine(_world.ArchiveFolder(), "old.zip.tmp");
        BackupWorld.Put(stale, "leftover");
        CatalogLoad load = await _world.LoadTextAsync(BackupWorld.CatalogText(_world.BackupFolder, saveFolder));
        FaultInjectingFileOperations files = new(new PhysicalFileOperations(_world.Clock), FaultPlan.None);
        RecordingProgress<OperationProgress> progress = new();

        EnsureBackupFailed failed = Assert.IsType<EnsureBackupFailed>(
            await BackupWorld.BackupAsync(_world.Engine(files), load, progress: progress, ct: Ct));

        Assert.Equal(ErrorCode.LayoutSaveFolderInsideBackup, failed.Error.Code);
        Assert.Equal(0, files.MutatingCalls);
        Assert.True(File.Exists(stale), "an overlapping layout must not even sweep");
        Assert.Empty(progress.Values);
        Assert.Equal(["old.zip.tmp", "saves"], Directory.GetFileSystemEntries(_world.ArchiveFolder()).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-288")]
    public async Task A_save_folder_that_contains_the_backup_root_fails_as_well()
    {
        string saveFolder = _world.Combine("everything");
        Directory.CreateDirectory(saveFolder);
        BackupWorld.Put(Path.Combine(saveFolder, "slot.dat"), "payload");
        CatalogLoad load = await _world.LoadTextAsync(BackupWorld.CatalogText(Path.Combine(saveFolder, "backups"), saveFolder));

        EnsureBackupFailed failed = Assert.IsType<EnsureBackupFailed>(await BackupWorld.BackupAsync(_world.Engine(), load, ct: Ct));

        Assert.Equal(ErrorCode.LayoutSaveFolderContainsBackup, failed.Error.Code);
        Assert.False(Directory.Exists(Path.Combine(saveFolder, "backups")));
    }

    // ------------------------------------------------------------------ the sweep

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-289")]
    public async Task A_stale_staging_file_in_the_games_own_folder_is_removed_and_another_games_is_left_alone()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync("alpha", "beta");
        _world.WriteSave("slot.dat");
        Directory.CreateDirectory(_world.ArchiveFolder("alpha"));
        Directory.CreateDirectory(_world.ArchiveFolder("beta"));
        string ownStale = Path.Combine(_world.ArchiveFolder("alpha"), ".00000000000000000000000000000001.zip.tmp");
        string otherStale = Path.Combine(_world.ArchiveFolder("beta"), ".00000000000000000000000000000001.zip.tmp");
        string notStaging = Path.Combine(_world.ArchiveFolder("alpha"), "notes.tmp");
        BackupWorld.Put(ownStale, "leftover");
        BackupWorld.Put(otherStale, "leftover");
        BackupWorld.Put(notStaging, "mine");

        Assert.IsType<EnsureBackupCreated>(await BackupWorld.BackupAsync(engine, load, ct: Ct));

        Assert.False(File.Exists(ownStale));
        Assert.True(File.Exists(otherStale));
        Assert.True(File.Exists(notStaging));
    }

    // ------------------------------------------------------------------ BAK-03: name and publish

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-290")]
    public async Task A_taken_name_moves_on_to_the_next_collision_number_and_never_replaces_the_existing_file()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        _world.WriteSave("slot.dat");
        Directory.CreateDirectory(_world.ArchiveFolder());
        string bare = Path.Combine(_world.ArchiveFolder(), "2026-12-11_080000.zip");
        string one = Path.Combine(_world.ArchiveFolder(), "2026-12-11_080000-1.zip");
        BackupWorld.PutBytes(bare, [9]);
        BackupWorld.PutBytes(one, [8]);

        EnsureBackupCreated created = Assert.IsType<EnsureBackupCreated>(await BackupWorld.BackupAsync(engine, load, ct: Ct));

        Assert.Equal("2026-12-11_080000-2.zip", created.Archive.Name.FileName);
        Assert.Equal([9], await File.ReadAllBytesAsync(bare, Ct));
        Assert.Equal([8], await File.ReadAllBytesAsync(one, Ct));
        Assert.True(await VerifiesAsync(created.Archive.FullPath));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-290")]
    public async Task When_the_bare_name_and_one_to_one_hundred_are_all_taken_the_backup_fails_and_deletes_its_staging_file()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        _world.WriteSave("slot.dat");
        Directory.CreateDirectory(_world.ArchiveFolder());
        List<string> taken = [Path.Combine(_world.ArchiveFolder(), "2026-12-11_080000.zip")];
        taken.AddRange(Enumerable.Range(1, 100).Select(n => Path.Combine(_world.ArchiveFolder(), $"2026-12-11_080000-{n}.zip")));
        foreach (string path in taken)
        {
            BackupWorld.PutBytes(path, [7]);
        }

        EnsureBackupFailed failed = Assert.IsType<EnsureBackupFailed>(await BackupWorld.BackupAsync(engine, load, ct: Ct));

        Assert.Equal(ErrorCode.RenameLimitReached, failed.Error.Code);
        Assert.Equal(_world.ArchiveFolder(), failed.Error.Arguments[0]);
        Assert.Equal(
            [.. taken.Order(StringComparer.Ordinal)],
            [.. Directory.GetFileSystemEntries(_world.ArchiveFolder()).Order(StringComparer.Ordinal)]);
        Assert.All(taken, path => Assert.Equal([7], File.ReadAllBytes(path)));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-291")]
    public async Task The_archive_name_is_taken_after_verification_not_before()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        _world.WriteSave("slot.dat");
        bool advanced = false;
        ActionProgress<OperationProgress> progress = new(report =>
        {
            if (report.Phase == OperationPhase.Verifying && !advanced)
            {
                advanced = true;
                _world.Clock.Advance(TimeSpan.FromHours(1));
            }
        });

        EnsureBackupCreated created = Assert.IsType<EnsureBackupCreated>(await BackupWorld.BackupAsync(engine, load, progress: progress, ct: Ct));

        Assert.True(advanced);
        Assert.Equal("2026-12-11_090000.zip", created.Archive.Name.FileName);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-292")]
    public async Task An_archive_that_fails_verification_is_deleted_and_nothing_is_published()
    {
        (_, CatalogLoad load) = await StartAsync();
        _world.WriteSave("slot.dat", new string('x', 4000));
        EngineServices engine = _world.Engine(new CorruptingFileOperations(new PhysicalFileOperations(_world.Clock)));

        EnsureBackupFailed failed = Assert.IsType<EnsureBackupFailed>(await BackupWorld.BackupAsync(engine, load, ct: Ct));

        Assert.Equal(ErrorCode.VerificationFailed, failed.Error.Code);
        Assert.Empty(Directory.GetFileSystemEntries(_world.ArchiveFolder()));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-340")]
    public async Task A_failed_verification_names_the_archive_folder_and_keeps_the_verifiers_cause()
    {
        (_, CatalogLoad load) = await StartAsync();
        _world.WriteSave("slot.dat", new string('x', 4000));
        EngineServices engine = _world.Engine(new CorruptingFileOperations(new PhysicalFileOperations(_world.Clock)));

        EnsureBackupFailed failed = Assert.IsType<EnsureBackupFailed>(await BackupWorld.BackupAsync(engine, load, ct: Ct));

        Assert.Equal(ErrorCode.VerificationFailed, failed.Error.Code);
        Assert.Equal([_world.ArchiveFolder()], failed.Error.Arguments);
        Assert.Equal(ErrorCode.ArchiveCorrupt, failed.Error.Cause);
        Assert.False(string.IsNullOrWhiteSpace(failed.Error.Detail));
    }

    // ------------------------------------------------------------------ D-P1: progress that reaches the acceptance shape

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-299")]
    public async Task A_five_megabyte_file_reports_at_least_four_monotonic_packing_steps_ending_at_the_total_and_one_final_publishing_report()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        const int Size = 5 * 1024 * 1024;
        Directory.CreateDirectory(_world.SaveFolder());
        await File.WriteAllBytesAsync(Path.Combine(_world.SaveFolder(), "save.dat"), new byte[Size], Ct);
        RecordingProgress<OperationProgress> progress = new();

        Assert.IsType<EnsureBackupCreated>(await BackupWorld.BackupAsync(engine, load, progress: progress, ct: Ct));

        IReadOnlyList<OperationProgress> reports = progress.Values;
        long[] packing = [.. reports.Where(report => report.Phase == OperationPhase.Packing).Select(report => report.BytesDone)];
        Assert.InRange(packing.Length, 4, 24);
        Assert.Equal(packing.Order(), packing);
        Assert.Equal(Size, packing[^1]);
        Assert.All(reports.Where(report => report.Phase == OperationPhase.Packing), report => Assert.Equal(Size, report.BytesTotal));
        OperationProgress last = reports[^1];
        Assert.Equal(OperationPhase.Publishing, last.Phase);
        Assert.True(last.IsFinal);
        Assert.Single(reports, report => report.IsFinal);
        Assert.Equal(
            [OperationPhase.Walking, OperationPhase.Packing, OperationPhase.Verifying, OperationPhase.Publishing],
            reports.Select(report => report.Phase).Distinct());
        long[] verifying = [.. reports.Where(report => report.Phase == OperationPhase.Verifying).Select(report => report.BytesDone)];
        Assert.InRange(verifying.Length, 2, 24);
        Assert.Equal(verifying.Order(), verifying);
        Assert.Equal(Size, verifying[^1]);
        Assert.All(reports, report => Assert.Equal(new OperationId(1), report.Id));
        Assert.All(reports, report => Assert.Null(report.ItemsDone));
        Assert.All(reports, report => Assert.Null(report.ItemsTotal));
    }

    // ------------------------------------------------------------------ cancellation before anything exists

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-293")]
    public async Task A_token_that_is_cancelled_before_the_call_returns_cancelled_and_touches_nothing()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        _world.WriteSave("slot.dat");
        using CancellationTokenSource cancelled = new();
        await cancelled.CancelAsync();

        Assert.IsType<EnsureBackupCancelled>(await BackupWorld.BackupAsync(engine, load, ct: cancelled.Token));

        Assert.False(Directory.Exists(_world.BackupFolder));
    }

    // ------------------------------------------------------------------ OD20: a caller that accepts no partial archive

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-295")]
    public async Task A_caller_that_accepts_no_partial_archive_stops_before_any_write_when_a_folder_is_unreadable()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        _world.WriteSave("slot.dat");
        _world.WriteSave("locked/hidden.dat");

        EnsureBackupResult result;
        using (SnapshotWalkerTests.DenyRead(Path.Combine(_world.SaveFolder(), "locked")))
        {
            result = await BackupWorld.BackupAsync(engine, load, options: EnsureBackupOptions.ForRestoreSafetyCopy, ct: Ct);
        }

        EnsureBackupFailed failed = Assert.IsType<EnsureBackupFailed>(result);
        Assert.Equal(ErrorCode.SaveFilesUnreadable, failed.Error.Code);
        Assert.EndsWith("locked", failed.Error.Arguments[0], StringComparison.Ordinal);
        Assert.Equal("locked", Assert.Single(failed.Unreadable).RelativePath);
        Assert.False(Directory.Exists(_world.BackupFolder));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-295")]
    public async Task A_caller_that_accepts_no_partial_archive_publishes_none_when_a_file_is_skipped_at_pack_time()
    {
        RequireWindowsLock();
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        string held = _world.WriteSave("held.dat");
        _world.WriteSave("other.dat");

        EnsureBackupResult result;
        using (FileStream hold = new(held, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            result = await BackupWorld.BackupAsync(engine, load, options: EnsureBackupOptions.ForRestoreSafetyCopy, ct: Ct);
        }

        EnsureBackupFailed failed = Assert.IsType<EnsureBackupFailed>(result);
        Assert.Equal(ErrorCode.SaveFilesUnreadable, failed.Error.Code);
        Assert.Equal("held.dat", Assert.Single(failed.Unreadable).RelativePath);
        Assert.Empty(Directory.GetFileSystemEntries(_world.ArchiveFolder()));
    }

    // ------------------------------------------------------------------ the backup root

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-296")]
    public async Task A_file_where_the_archive_folder_belongs_is_a_backup_root_that_cannot_be_used()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        _world.WriteSave("slot.dat");
        Directory.CreateDirectory(_world.BackupFolder);
        BackupWorld.Put(_world.ArchiveFolder(), "not a directory");

        EnsureBackupFailed failed = Assert.IsType<EnsureBackupFailed>(await BackupWorld.BackupAsync(engine, load, ct: Ct));

        Assert.Equal(ErrorCode.BackupRootUnavailable, failed.Error.Code);
        Assert.Equal(Path.GetFullPath(_world.BackupFolder), Path.GetFullPath(failed.Error.Arguments[0]), ignoreCase: true);
        Assert.Empty(Directory.GetFiles(_world.BackupFolder, "*.zip", SearchOption.AllDirectories));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-296")]
    public async Task A_catalog_with_no_backup_root_fails_as_unavailable_and_names_the_catalog()
    {
        _world.WriteSave("slot.dat");
        CatalogLoad load = await _world.LoadTextAsync(BackupWorld.CatalogText(null, _world.SaveFolder()));

        EnsureBackupFailed failed = Assert.IsType<EnsureBackupFailed>(await BackupWorld.BackupAsync(_world.Engine(), load, ct: Ct));

        Assert.Equal(ErrorCode.BackupRootUnavailable, failed.Error.Code);
        Assert.Equal(_world.CatalogPath, failed.Error.Arguments[0]);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-296")]
    public async Task A_save_template_that_does_not_expand_fails_with_the_path_error_and_writes_nothing()
    {
        CatalogLoad load = await _world.LoadTextAsync(BackupWorld.CatalogText(_world.BackupFolder, "%NOT_A_REAL_VARIABLE%/saves"));

        EnsureBackupFailed failed = Assert.IsType<EnsureBackupFailed>(await BackupWorld.BackupAsync(_world.Engine(), load, ct: Ct));

        Assert.Equal(ErrorCode.PathUnresolvedVariable, failed.Error.Code);
        Assert.False(Directory.Exists(_world.BackupFolder));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-297")]
    public async Task A_backup_root_on_the_save_folders_own_volume_is_accepted_and_no_archive_is_ever_named_pre_restore()
    {
        (EngineServices engine, CatalogLoad load) = await StartAsync();
        _world.WriteSave("slot.dat");

        EnsureBackupCreated first = Assert.IsType<EnsureBackupCreated>(await BackupWorld.BackupAsync(engine, load, ct: Ct));
        EnsureBackupCreated second = Assert.IsType<EnsureBackupCreated>(await BackupWorld.BackupAsync(engine, load, ct: Ct));

        Assert.StartsWith(Path.GetPathRoot(_world.SaveFolder())!, first.Archive.FullPath, StringComparison.OrdinalIgnoreCase);
        Assert.All(new[] { first, second }, created => Assert.DoesNotContain("pre-restore", created.Archive.Name.FileName, StringComparison.Ordinal));
        Assert.False(first.Archive.Name.IsLegacySafetyCopy);
    }

    // ------------------------------------------------------------------ test seams

    private sealed class ActionProgress<T>(Action<T> action) : IProgress<T>
    {
        public void Report(T value) => action(value);
    }

    /// <summary>The real file seam, except that the archive it writes is cut in half afterwards, as a failing disk could leave it.</summary>
    internal sealed class CorruptingFileOperations(IFileOperations inner) : IFileOperations
    {
        public Task CreateDirectoryAsync(string path, CancellationToken cancellationToken) => inner.CreateDirectoryAsync(path, cancellationToken);

        public Task WriteNewAsync(string path, ReadOnlyMemory<byte> content, CancellationToken cancellationToken) => inner.WriteNewAsync(path, content, cancellationToken);

        public Task WriteDurableAsync(string path, ReadOnlyMemory<byte> content, CancellationToken cancellationToken) => inner.WriteDurableAsync(path, content, cancellationToken);

        public Task ReplaceFileAsync(string sourcePath, string targetPath, CancellationToken cancellationToken) => inner.ReplaceFileAsync(sourcePath, targetPath, cancellationToken);

        public Task PublishNewAsync(string sourcePath, string targetPath, CancellationToken cancellationToken) => inner.PublishNewAsync(sourcePath, targetPath, cancellationToken);

        public Task MoveDirectoryAsync(string sourcePath, string targetPath, CancellationToken cancellationToken) => inner.MoveDirectoryAsync(sourcePath, targetPath, cancellationToken);

        public Task DeleteFileAsync(string path, CancellationToken cancellationToken) => inner.DeleteFileAsync(path, cancellationToken);

        public Task DeleteDirectoryAsync(string path, CancellationToken cancellationToken) => inner.DeleteDirectoryAsync(path, cancellationToken);

        public async Task CreateArchiveAsync(string stagingPath, ArchivePayload payload, IProgress<long>? progress, CancellationToken cancellationToken)
        {
            await inner.CreateArchiveAsync(stagingPath, payload, progress, cancellationToken).ConfigureAwait(false);
            await using FileStream stream = new(stagingPath, FileMode.Open, FileAccess.Write, FileShare.None);
            stream.SetLength(stream.Length / 2);
        }

        public Task ExtractArchiveAsync(string archivePath, string destinationDirectory, ExtractionPlan plan, IProgress<long>? progress, CancellationToken cancellationToken) =>
            inner.ExtractArchiveAsync(archivePath, destinationDirectory, plan, progress, cancellationToken);

        public Task CopyNewAsync(string sourcePath, string targetPath, IProgress<long>? progress, CancellationToken cancellationToken) => inner.CopyNewAsync(sourcePath, targetPath, progress, cancellationToken);

        public Task AppendLineAsync(string path, string line, CancellationToken cancellationToken) => inner.AppendLineAsync(path, line, cancellationToken);

        public ValueTask<Stream> OpenSharedReadAsync(string path, CancellationToken cancellationToken) => inner.OpenSharedReadAsync(path, cancellationToken);
    }
}
