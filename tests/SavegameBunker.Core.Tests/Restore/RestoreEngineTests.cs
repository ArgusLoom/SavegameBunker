using System.IO.Compression;
using System.Text;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Paths;
using SavegameBunker.Core.Progress;
using SavegameBunker.Core.Restore;
using SavegameBunker.Core.Tests.Faults;

namespace SavegameBunker.Core.Tests.Restore;

/// <summary>
/// <see cref="RestoreEngine"/> up to the swap and the swap's happy path (RST-01 to RST-06): the round trip, the front gate
/// (question, probe, safety copy, open journal, progress) and the extraction check. The order of the calls is pinned in
/// <see cref="RestoreJournalOrderTests"/>.
/// </summary>
public sealed class RestoreEngineTests : IDisposable
{
    private readonly RestoreWorld _world = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _world.Dispose();

    private void SetTimes(DateTime stamp)
    {
        foreach (string file in Directory.EnumerateFiles(_world.SaveFolder, "*", SearchOption.AllDirectories))
        {
            File.SetLastWriteTimeUtc(file, stamp);
        }
    }

    // ------------------------------------------------------------------ the tracer

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-070")]
    public async Task A_backed_up_tree_with_a_zero_byte_file_and_an_empty_folder_is_restored_with_its_times_and_leaves_nothing_behind()
    {
        CatalogLoad load = await _world.Backup.LoadAsync();
        _world.Backup.WriteSave("slot.dat", "first");
        _world.Backup.WriteSave("nested/deep.dat", "deep");
        _world.Backup.WriteSave("zero.bin", string.Empty);
        Directory.CreateDirectory(Path.Combine(_world.SaveFolder, "emptydir"));
        DateTime stamp = new(2026, 11, 2, 9, 30, 10, DateTimeKind.Utc);
        SetTimes(stamp);
        SortedDictionary<string, string?> original = RestoreWorld.TreeOf(_world.SaveFolder);
        EngineServices engine = _world.Backup.Engine();
        StoredArchive archive = await _world.BackUpAsync(load);

        _world.Backup.WriteSave("slot.dat", "second");
        _world.Backup.WriteSave("extra.dat", "extra");
        File.Delete(Path.Combine(_world.SaveFolder, "nested", "deep.dat"));
        Directory.Delete(Path.Combine(_world.SaveFolder, "emptydir"));

        RestoreRun run = await RestoreWorld.RestoreAsync(engine, load, archive);

        RestoreRestored restored = Assert.IsType<RestoreRestored>(run.Outcome);
        Assert.Equal(original, RestoreWorld.TreeOf(_world.SaveFolder));
        foreach (string file in Directory.EnumerateFiles(_world.SaveFolder, "*", SearchOption.AllDirectories))
        {
            Assert.Equal(stamp, File.GetLastWriteTimeUtc(file));
        }

        BackupArchiveRef safety = Assert.IsType<BackupArchiveRef>(restored.SafetyCopy);
        Assert.True(File.Exists(safety.FullPath));
        Assert.NotEqual(archive.FullPath, safety.FullPath);
        Assert.Null(restored.LeftoverPath);
        Assert.Empty(restored.FoundLeftovers);
        Assert.Empty(_world.RestoreSiblings());
        Assert.Empty(_world.JournalFiles());
        Assert.False(Directory.Exists(Path.Combine(_world.SaveFolder, ".savegamebunker")));
        Assert.Equal(1, run.SwapBegins);
    }

    // ------------------------------------------------------------------ a safety copy too large to restore

    [Theory]
    [InlineData(2, true)]
    [InlineData(3, false)]
    [Trait("Behavior", "BHV-RESTORE-163")]
    public async Task A_restore_whose_safety_copy_is_over_a_restore_limit_says_so(int fileLimit, bool over)
    {
        (CatalogLoad load, StoredArchive archive) = await ArchivedAsync();
        _world.Backup.WriteSave("more.dat", "a second file, only in the saves on disk");
        EngineServices engine = _world.Backup.Engine();
        RestoreLimits limits = new(fileLimit, 100, 1000);
        ((BackupEngine)engine.Backup).Limits = limits;

        RestoreRun run = await RestoreWorld.RestoreAsync(engine, load, archive);

        RestoreRestored restored = Assert.IsType<RestoreRestored>(run.Outcome);
        Assert.NotNull(restored.SafetyCopy);
        Assert.Equal(over ? limits : null, restored.SafetyCopyOverRestoreLimits);
        Assert.True(restored.ArchiveIsComplete);
    }

    // ------------------------------------------------------------------ helpers of the front gate

    private static void RequireWindowsLock()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("platform: file-lock an exclusive handle blocks other opens only on Windows");
        }
    }

    // One archive of the saves as they were, then a changed save, so the restore owes a real safety copy.
    private async Task<(CatalogLoad Load, StoredArchive Archive)> ArchivedAsync(string slotContent = "first")
    {
        CatalogLoad load = await _world.Backup.LoadAsync();
        _world.Backup.WriteSave("slot.dat", slotContent);
        _world.Backup.WriteSave("nested/deep.dat", "deep");
        StoredArchive archive = await _world.BackUpAsync(load);
        _world.Backup.WriteSave("slot.dat", slotContent + "-changed");
        return (load, archive);
    }

    private FaultInjectingFileOperations Recording(FaultPlan? plan = null) => new(new PhysicalFileOperations(_world.Backup.Clock), plan ?? FaultPlan.None);

    // The archive folder as bytes per name, so "unchanged" is one assertion.
    private SortedDictionary<string, byte[]> ArchiveBytes()
    {
        SortedDictionary<string, byte[]> bytes = new(StringComparer.Ordinal);
        if (Directory.Exists(_world.ArchiveFolder))
        {
            foreach (string path in Directory.EnumerateFiles(_world.ArchiveFolder))
            {
                bytes[Path.GetFileName(path)] = File.ReadAllBytes(path);
            }
        }

        return bytes;
    }

    private static string First(OperationError error) => error.Arguments[0];

    // ------------------------------------------------------------------ the question (BHV-RESTORE-071, 072)

    [Theory]
    [Trait("Behavior", "BHV-RESTORE-071")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_question_says_whether_the_manifest_holds_every_file_whatever_the_name_says(bool partial)
    {
        (CatalogLoad load, StoredArchive archive) = await ArchivedAsync();
        if (partial)
        {
            MarkSkipped(archive.FullPath, "lost.dat");
        }

        RestoreRun run = await RestoreWorld.RestoreAsync(_world.Backup.Engine(), load, archive, answer: false);

        RestorePrompt prompt = Assert.Single(run.Prompts);
        Assert.Equal(ArchiveKind.Complete, prompt.Archive.Kind);
        Assert.Equal(!partial, prompt.ArchiveIsComplete);
    }

    [Theory]
    [Trait("Behavior", "BHV-RESTORE-071")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_result_says_whether_the_restored_archive_holds_every_file(bool partial)
    {
        (CatalogLoad load, StoredArchive archive) = await ArchivedAsync();
        if (partial)
        {
            MarkSkipped(archive.FullPath, "lost.dat");
        }

        RestoreRun run = await RestoreWorld.RestoreAsync(_world.Backup.Engine(), load, archive);

        RestoreRestored restored = Assert.IsType<RestoreRestored>(run.Outcome);
        Assert.Equal(!partial, restored.ArchiveIsComplete);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-166")]
    public async Task A_v1_backup_named_partial_says_so_in_the_question_and_in_the_result()
    {
        (CatalogLoad load, StoredArchive archive) = await ArchivedAsync();
        RemoveManifest(archive.FullPath);
        string partial = Path.Combine(Path.GetDirectoryName(archive.FullPath)!, Path.GetFileNameWithoutExtension(archive.FullPath) + "-partial.zip");
        File.Move(archive.FullPath, partial);
        EngineServices engine = _world.Backup.Engine();
        StoredArchive v1 = _world.ArchiveAt(engine, partial, archive.Game.Value);

        RestoreRun run = await RestoreWorld.RestoreAsync(engine, load, v1);

        Assert.False(Assert.Single(run.Prompts).ArchiveIsComplete);
        Assert.False(Assert.IsType<RestoreRestored>(run.Outcome).ArchiveIsComplete);
    }

    // Without its manifest an archive is one of v1.
    private static void RemoveManifest(string archivePath)
    {
        using ZipArchive zip = ZipFile.Open(archivePath, ZipArchiveMode.Update);
        zip.GetEntry(ArchivePayload.ManifestEntryName)!.Delete();
    }

    // Rewrites the manifest so it records one file as skipped, which is a partial archive under a complete archive's name.
    private static void MarkSkipped(string archivePath, string path)
    {
        using ZipArchive zip = ZipFile.Open(archivePath, ZipArchiveMode.Update);
        ZipArchiveEntry entry = zip.GetEntry(ArchivePayload.ManifestEntryName)!;
        using MemoryStream bytes = new();
        using (Stream source = entry.Open())
        {
            source.CopyTo(bytes);
        }

        Manifest manifest = ManifestJson.Parse(bytes.ToArray(), archivePath).Value!;
        byte[] rewritten = ManifestJson.Serialize(Manifest.Create(
            manifest.GameId,
            manifest.SaveDirTemplate,
            manifest.CreatedUtc,
            manifest.Files,
            manifest.EmptyDirectories,
            [new UnreadablePath(path, UnreadableReason.Other)],
            manifest.ChangedWhileRead));
        entry.Delete();
        using Stream target = zip.CreateEntry(ArchivePayload.ManifestEntryName).Open();
        target.Write(rewritten);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-071")]
    public async Task The_question_names_the_archive_as_it_is_on_disk_not_as_the_caller_passed_it()
    {
        (CatalogLoad load, StoredArchive archive) = await ArchivedAsync();
        StoredArchive stale = archive with { TakenAt = archive.TakenAt.AddDays(-30), Kind = ArchiveKind.Partial };

        RestoreRun run = await RestoreWorld.RestoreAsync(_world.Backup.Engine(), load, stale, answer: false);

        Assert.Equal(archive, Assert.Single(run.Prompts).Archive);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-071")]
    public async Task The_question_carries_the_cataloged_folder_the_target_the_archive_and_the_newest_save_write()
    {
        (CatalogLoad load, StoredArchive archive) = await ArchivedAsync();
        DateTime older = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);
        DateTime newest = new(2026, 12, 2, 9, 30, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(Path.Combine(_world.SaveFolder, "nested", "deep.dat"), older);
        File.SetLastWriteTimeUtc(Path.Combine(_world.SaveFolder, "slot.dat"), newest);

        RestoreRun run = await RestoreWorld.RestoreAsync(_world.Backup.Engine(), load, archive, answer: false);

        RestorePrompt prompt = Assert.Single(run.Prompts);
        Assert.Equal(RestoreWorld.Game, prompt.Game.Value);
        Assert.Equal(archive, prompt.Archive);
        Assert.True(WindowsPathComparer.Instance.Equals(_world.SaveFolder, prompt.SaveFolder));
        Assert.True(WindowsPathComparer.Instance.Equals(_world.SaveFolder, prompt.Target));
        Assert.Equal(newest, prompt.LiveNewestWriteUtc);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-071")]
    public async Task The_newest_save_write_is_null_for_a_missing_and_for_an_empty_save_folder()
    {
        (CatalogLoad load, StoredArchive archive) = await ArchivedAsync();
        Directory.Delete(_world.SaveFolder, recursive: true);
        RestoreRun missing = await RestoreWorld.RestoreAsync(_world.Backup.Engine(), load, archive, answer: false);
        Assert.Null(Assert.Single(missing.Prompts).LiveNewestWriteUtc);

        Directory.CreateDirectory(_world.SaveFolder);
        RestoreRun empty = await RestoreWorld.RestoreAsync(_world.Backup.Engine(), load, archive, answer: false);
        Assert.Null(Assert.Single(empty.Prompts).LiveNewestWriteUtc);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-072")]
    public async Task A_declined_restore_writes_nothing_and_reports_nothing()
    {
        (CatalogLoad load, StoredArchive archive) = await ArchivedAsync();
        SortedDictionary<string, byte[]> archivesBefore = ArchiveBytes();
        SortedDictionary<string, string?> savesBefore = RestoreWorld.TreeOf(_world.SaveFolder);
        FaultInjectingFileOperations files = Recording();

        RestoreRun run = await RestoreWorld.RestoreAsync(_world.Backup.Engine(files), load, archive, answer: false);

        Assert.IsType<RestoreDeclined>(run.Outcome);
        Assert.Single(run.Prompts);
        Assert.Empty(run.Progress);
        Assert.Equal(0, run.SwapBegins);
        Assert.Empty(files.CallLog);
        Assert.Equal(archivesBefore.Keys, ArchiveBytes().Keys);
        foreach ((string name, byte[] bytes) in archivesBefore)
        {
            Assert.Equal(bytes, ArchiveBytes()[name]);
        }

        Assert.Equal(savesBefore, RestoreWorld.TreeOf(_world.SaveFolder));
        Assert.False(Directory.Exists(_world.JournalsFolder));
        Assert.Empty(_world.RestoreSiblings());
    }

    // ------------------------------------------------------------------ the probe (BHV-RESTORE-073)

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-073")]
    public async Task A_save_file_another_process_holds_stops_the_restore_before_any_write_and_names_the_file()
    {
        RequireWindowsLock();
        (CatalogLoad load, StoredArchive archive) = await ArchivedAsync();
        SortedDictionary<string, byte[]> archivesBefore = ArchiveBytes();
        FaultInjectingFileOperations files = Recording();
        string held = Path.Combine(_world.SaveFolder, "slot.dat");
        using FileStream hold = new(held, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        RestoreRun run = await RestoreWorld.RestoreAsync(_world.Backup.Engine(files), load, archive);

        EnsureBackupFailed failed = Assert.IsType<EnsureBackupFailed>(Assert.IsType<RestoreStopped>(run.Outcome).SafetyCopyResult);
        Assert.Equal(ErrorCode.SaveFilesUnreadable, failed.Error.Code);
        Assert.True(WindowsPathComparer.Instance.Equals(held, First(failed.Error)));
        Assert.Contains(failed.Unreadable, path => path.RelativePath == "slot.dat" && path.Reason == UnreadableReason.SharingViolation);
        Assert.Single(run.Prompts);
        Assert.Empty(files.CallLog);
        Assert.Equal(archivesBefore.Keys, ArchiveBytes().Keys);
        Assert.Empty(_world.JournalFiles());
        Assert.Empty(_world.RestoreSiblings());
    }

    // ------------------------------------------------------------------ the safety gate (BHV-RESTORE-074, RST-05)

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-074")]
    public async Task A_safety_copy_that_fails_stops_the_restore_and_reports_only_step_one()
    {
        (CatalogLoad load, StoredArchive archive) = await ArchivedAsync();
        SortedDictionary<string, string?> savesBefore = RestoreWorld.TreeOf(_world.SaveFolder);

        // After the question the archive folder is replaced by a file, so EnsureBackup cannot create its folder.
        RestoreRun run = await RestoreWorld.RestoreAsync(
            _world.Backup.Engine(),
            load,
            archive,
            whileAsking: _ =>
            {
                Directory.Delete(_world.ArchiveFolder, recursive: true);
                File.WriteAllText(_world.ArchiveFolder, "not a folder");
            });

        EnsureBackupFailed failed = Assert.IsType<EnsureBackupFailed>(Assert.IsType<RestoreStopped>(run.Outcome).SafetyCopyResult);
        Assert.Equal(ErrorCode.BackupRootUnavailable, failed.Error.Code);
        Assert.Equal([OperationPhase.Walking], run.Steps);
        Assert.Equal(0, run.SwapBegins);
        Assert.Equal(savesBefore, RestoreWorld.TreeOf(_world.SaveFolder));
        Assert.Empty(_world.JournalFiles());
        Assert.Empty(_world.RestoreSiblings());
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-074")]
    public async Task A_safety_copy_that_is_reused_lets_the_restore_continue_and_names_the_archive_that_served()
    {
        CatalogLoad load = await _world.Backup.LoadAsync();
        _world.Backup.WriteSave("slot.dat", "first");
        StoredArchive archive = await _world.BackUpAsync(load);
        string before = Assert.Single(ArchiveBytes().Keys);

        RestoreRun run = await RestoreWorld.RestoreAsync(_world.Backup.Engine(), load, archive);

        RestoreRestored restored = Assert.IsType<RestoreRestored>(run.Outcome);
        Assert.Equal(archive.FullPath, restored.SafetyCopy!.FullPath);
        Assert.Equal([before], ArchiveBytes().Keys);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-074")]
    public async Task A_cancel_inside_the_safety_copy_cancels_the_restore_and_leaves_no_journal_and_no_staging_file()
    {
        (CatalogLoad load, StoredArchive archive) = await ArchivedAsync();
        SortedDictionary<string, string?> savesBefore = RestoreWorld.TreeOf(_world.SaveFolder);
        using CancellationTokenSource cancel = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        FaultInjectingFileOperations files = Recording(FaultPlan.CancelAfter(1, cancel));

        RestoreRun run = await RestoreWorld.RestoreAsync(_world.Backup.Engine(files), load, archive, ct: cancel.Token);

        Assert.IsType<RestoreCancelled>(run.Outcome);
        Assert.True(files.Triggered);
        Assert.Equal(savesBefore, RestoreWorld.TreeOf(_world.SaveFolder));
        Assert.Empty(_world.JournalFiles());
        Assert.Empty(_world.RestoreSiblings());
        Assert.Equal([archive.FileName], ArchiveBytes().Keys);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-074")]
    public async Task A_safety_copy_is_an_ordinary_archive_the_result_names_by_the_path_of_a_file_that_exists()
    {
        (CatalogLoad load, StoredArchive archive) = await ArchivedAsync();

        RestoreRun run = await RestoreWorld.RestoreAsync(_world.Backup.Engine(), load, archive);

        BackupArchiveRef safety = Assert.IsType<RestoreRestored>(run.Outcome).SafetyCopy!;
        Assert.Contains(Directory.EnumerateFiles(_world.ArchiveFolder), path => WindowsPathComparer.Instance.Equals(path, safety.FullPath));
        Assert.False(safety.Name.IsLegacySafetyCopy);
        Assert.Equal(ArchiveKind.Complete, safety.Name.Kind);
        Assert.DoesNotContain("pre-restore", safety.Name.FileName, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-074")]
    public async Task A_missing_and_an_empty_save_folder_restore_with_no_safety_copy_and_no_new_archive()
    {
        (CatalogLoad load, StoredArchive archive) = await ArchivedAsync();
        SortedDictionary<string, string?> original = RestoreWorld.TreeOf(_world.SaveFolder);
        original["slot.dat"] = "first";

        Directory.Delete(_world.SaveFolder, recursive: true);
        RestoreRestored fromMissing = Assert.IsType<RestoreRestored>((await RestoreWorld.RestoreAsync(_world.Backup.Engine(), load, archive)).Outcome);
        Assert.Null(fromMissing.SafetyCopy);
        Assert.Equal(original, RestoreWorld.TreeOf(_world.SaveFolder));
        Assert.Equal([archive.FileName], ArchiveBytes().Keys);

        Directory.Delete(_world.SaveFolder, recursive: true);
        Directory.CreateDirectory(_world.SaveFolder);
        RestoreRestored fromEmpty = Assert.IsType<RestoreRestored>((await RestoreWorld.RestoreAsync(_world.Backup.Engine(), load, archive)).Outcome);
        Assert.Null(fromEmpty.SafetyCopy);
        Assert.Equal(original, RestoreWorld.TreeOf(_world.SaveFolder));
        Assert.Equal([archive.FileName], ArchiveBytes().Keys);
        Assert.Empty(_world.RestoreSiblings());
        Assert.Empty(_world.JournalFiles());
    }

    // ------------------------------------------------------------------ an open journal (BHV-RESTORE-075)

    private async Task PublishJournalAsync(EngineServices engine, params string[] ids)
    {
        foreach (string id in ids)
        {
            await engine.Journals.PublishAsync(JournalSamples.Plan(_world.Backup.Combine("elsewhere"), _world.SaveFolder, id), Ct);
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-075")]
    public async Task A_valid_journal_that_names_the_target_refuses_the_restore_before_the_question()
    {
        (CatalogLoad load, StoredArchive archive) = await ArchivedAsync();
        EngineServices engine = _world.Backup.Engine();
        await PublishJournalAsync(engine, JournalSamples.NewId());
        SortedDictionary<string, string?> savesBefore = RestoreWorld.TreeOf(_world.SaveFolder);

        RestoreRun run = await RestoreWorld.RestoreAsync(engine, load, archive);

        RestoreFailed failed = Assert.IsType<RestoreFailed>(run.Outcome);
        Assert.Equal(ErrorCode.RestoreInterrupted, failed.Error.Code);
        Assert.True(failed.RecoveryPending);
        Assert.True(WindowsPathComparer.Instance.Equals(_world.SaveFolder, First(failed.Error)));
        Assert.Empty(run.Prompts);
        Assert.Equal(savesBefore, RestoreWorld.TreeOf(_world.SaveFolder));
        Assert.Single(_world.JournalFiles());
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-075")]
    public async Task A_conflicting_pair_of_journals_for_the_target_refuses_the_restore_too()
    {
        (CatalogLoad load, StoredArchive archive) = await ArchivedAsync();
        EngineServices engine = _world.Backup.Engine();
        await PublishJournalAsync(engine, JournalSamples.NewId(), JournalSamples.NewId());

        RestoreRun run = await RestoreWorld.RestoreAsync(engine, load, archive);

        RestoreFailed failed = Assert.IsType<RestoreFailed>(run.Outcome);
        Assert.Equal(ErrorCode.RestoreInterrupted, failed.Error.Code);
        Assert.Empty(run.Prompts);
        Assert.Equal(2, _world.JournalFiles().Length);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-075")]
    public async Task A_journals_folder_that_cannot_be_listed_refuses_the_restore_with_its_own_code()
    {
        (CatalogLoad load, StoredArchive archive) = await ArchivedAsync();
        Directory.CreateDirectory(Path.GetDirectoryName(_world.JournalsFolder)!);
        await File.WriteAllTextAsync(_world.JournalsFolder, "a file where the folder should be", Ct);

        RestoreRun run = await RestoreWorld.RestoreAsync(_world.Backup.Engine(), load, archive);

        RestoreFailed failed = Assert.IsType<RestoreFailed>(run.Outcome);
        Assert.Equal(ErrorCode.JournalFolderUnavailable, failed.Error.Code);
        Assert.False(failed.RecoveryPending);
        Assert.Equal(_world.JournalsFolder, First(failed.Error));
        Assert.Empty(run.Prompts);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-075")]
    public async Task A_journal_that_names_another_target_does_not_refuse_the_restore()
    {
        (CatalogLoad load, StoredArchive archive) = await ArchivedAsync();
        EngineServices engine = _world.Backup.Engine();
        await engine.Journals.PublishAsync(JournalSamples.Plan(_world.Backup.Combine("elsewhere"), _world.Backup.Combine("saves", "other-game")), Ct);

        RestoreRun run = await RestoreWorld.RestoreAsync(engine, load, archive);

        Assert.IsType<RestoreRestored>(run.Outcome);
        Assert.Single(run.Prompts);
        Assert.Single(_world.JournalFiles());
    }

    // ------------------------------------------------------------------ what is refused before the question (BHV-RESTORE-130)

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-130")]
    public async Task An_archive_outside_the_games_archive_folder_is_refused_before_the_question()
    {
        (CatalogLoad load, StoredArchive archive) = await ArchivedAsync();
        string elsewhere = _world.Backup.Combine("elsewhere", "copy.zip");
        Directory.CreateDirectory(Path.GetDirectoryName(elsewhere)!);
        File.Copy(archive.FullPath, elsewhere);

        RestoreRun run = await RestoreWorld.RestoreAsync(_world.Backup.Engine(), load, archive with { FullPath = elsewhere, FileName = "copy.zip" });

        RestoreFailed failed = Assert.IsType<RestoreFailed>(run.Outcome);
        Assert.Equal(ErrorCode.ArchiveNotInBackupFolder, failed.Error.Code);
        Assert.Equal(elsewhere, First(failed.Error));
        Assert.Empty(run.Prompts);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-130")]
    public async Task An_archive_of_another_game_copied_into_this_games_folder_is_refused_before_the_question_and_nothing_is_written()
    {
        CatalogLoad load = await _world.Backup.LoadAsync("alpha", "beta");
        _world.Backup.WriteSave("slot.dat", "alpha-save");
        _world.Backup.WriteSave("b.dat", "beta-save", id: "beta");
        StoredArchive betaArchive = await _world.BackUpAsync(load, "beta");
        Directory.CreateDirectory(_world.ArchiveFolder);
        string copied = Path.Combine(_world.ArchiveFolder, betaArchive.FileName);
        File.Copy(betaArchive.FullPath, copied);
        EngineServices engine = _world.Backup.Engine();
        StoredArchive handMade = _world.ArchiveAt(engine, copied);
        SortedDictionary<string, string?> savesBefore = RestoreWorld.TreeOf(_world.SaveFolder);

        RestoreRun run = await RestoreWorld.RestoreAsync(engine, load, handMade);

        RestoreFailed failed = Assert.IsType<RestoreFailed>(run.Outcome);
        Assert.Equal(ErrorCode.ArchiveGameMismatch, failed.Error.Code);
        Assert.Equal(copied, First(failed.Error));
        Assert.Empty(run.Prompts);
        Assert.Equal(savesBefore, RestoreWorld.TreeOf(_world.SaveFolder));
        Assert.Equal([betaArchive.FileName], ArchiveBytes().Keys);
        Assert.Empty(_world.JournalFiles());
        Assert.Empty(_world.RestoreSiblings());
    }

    // ------------------------------------------------------------------ progress (BHV-RESTORE-076)

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-076")]
    public async Task A_restore_reports_walking_extracting_and_swapping_once_each_and_nothing_final()
    {
        (CatalogLoad load, StoredArchive archive) = await ArchivedAsync();

        RestoreRun run = await RestoreWorld.RestoreAsync(_world.Backup.Engine(), load, archive);

        Assert.IsType<RestoreRestored>(run.Outcome);
        IReadOnlyList<OperationPhase> steps = run.Steps;
        Assert.Equal(OperationPhase.Walking, steps[0]);
        Assert.Equal([OperationPhase.Extracting, OperationPhase.Swapping], steps.Skip(steps.Count - 2));
        Assert.All(steps.Skip(1).Take(steps.Count - 3), phase => Assert.Contains(phase, new[] { OperationPhase.Hashing, OperationPhase.Packing, OperationPhase.Verifying }));
        Assert.Single(run.Progress, report => report.Phase == OperationPhase.Walking);
        Assert.Single(run.Progress, report => report.Phase == OperationPhase.Swapping);
        Assert.DoesNotContain(run.Progress, report => report.IsFinal || report.Phase == OperationPhase.Publishing);
        Assert.All(run.Progress, report => Assert.Equal(1, report.Id.Value));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-076")]
    public async Task A_restore_with_nothing_to_protect_reports_exactly_the_three_steps()
    {
        (CatalogLoad load, StoredArchive archive) = await ArchivedAsync();
        Directory.Delete(_world.SaveFolder, recursive: true);

        RestoreRun run = await RestoreWorld.RestoreAsync(_world.Backup.Engine(), load, archive);

        Assert.IsType<RestoreRestored>(run.Outcome);
        Assert.Equal([OperationPhase.Walking, OperationPhase.Extracting, OperationPhase.Swapping], run.Steps);
    }

    // ------------------------------------------------------------------ extraction failures stay inside (BHV-RESTORE-132)

    // The first byte of a deflated entry holds BFINAL and the two block-type bits; type 3 is reserved, so the inflater refuses it.
    private static void DamageDeflatedEntry(string archivePath, string entryName)
    {
        byte[] bytes = File.ReadAllBytes(archivePath);
        for (int offset = 0; offset + 30 < bytes.Length; offset++)
        {
            if (bytes[offset] != 0x50 || bytes[offset + 1] != 0x4B || bytes[offset + 2] != 0x03 || bytes[offset + 3] != 0x04)
            {
                continue;
            }

            int nameLength = BitConverter.ToUInt16(bytes, offset + 26);
            int extraLength = BitConverter.ToUInt16(bytes, offset + 28);
            if (Encoding.UTF8.GetString(bytes, offset + 30, nameLength) != entryName)
            {
                continue;
            }

            Assert.Equal(8, BitConverter.ToUInt16(bytes, offset + 8));
            bytes[offset + 30 + nameLength + extraLength] |= 0x06;
            File.WriteAllBytes(archivePath, bytes);
            return;
        }

        Assert.Fail($"The archive has no local entry named {entryName}.");
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-132")]
    public async Task An_entry_damaged_after_its_manifest_is_a_corrupt_archive_and_no_exception_escapes()
    {
        (CatalogLoad load, StoredArchive archive) = await ArchivedAsync(new string('x', 4000));
        DamageDeflatedEntry(archive.FullPath, "slot.dat");
        SortedDictionary<string, string?> savesBefore = RestoreWorld.TreeOf(_world.SaveFolder);

        RestoreRun run = await RestoreWorld.RestoreAsync(_world.Backup.Engine(), load, archive);

        RestoreFailed failed = Assert.IsType<RestoreFailed>(run.Outcome);
        Assert.Equal(ErrorCode.ArchiveCorrupt, failed.Error.Code);
        Assert.Equal(archive.FullPath, First(failed.Error));
        Assert.False(failed.RecoveryPending);
        Assert.Equal(savesBefore, RestoreWorld.TreeOf(_world.SaveFolder));
        Assert.Empty(_world.RestoreSiblings());
        Assert.Empty(_world.JournalFiles());
        Assert.Equal(0, run.SwapBegins);
    }

    // ------------------------------------------------------------------ the extraction check

    private async Task<(ExtractionVerifier Verifier, Manifest Manifest, string Staging)> StageAsync()
    {
        CatalogLoad load = await _world.Backup.LoadAsync();
        _world.Backup.WriteSave("slot.dat", "first-bytes");
        _world.Backup.WriteSave("nested/deep.dat", "deep-bytes");
        Directory.CreateDirectory(Path.Combine(_world.SaveFolder, "emptydir"));
        EngineServices engine = _world.Backup.Engine();
        StoredArchive archive = await _world.BackUpAsync(load);
        Manifest manifest = (await engine.Archives.ReadManifestAsync(archive, Ct)).Value!;

        string staging = _world.Backup.Combine("staging");
        foreach (ManifestFile file in manifest.Files)
        {
            string path = Path.Combine(staging, file.Path.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.Copy(Path.Combine(_world.SaveFolder, file.Path.Replace('/', Path.DirectorySeparatorChar)), path);
            File.SetLastWriteTimeUtc(path, file.LastWriteUtc);
        }

        foreach (string directory in manifest.EmptyDirectories)
        {
            Directory.CreateDirectory(Path.Combine(staging, directory));
        }

        PhysicalFileOperations files = new(_world.Backup.Clock);
        ExtractionVerifier verifier = new(engine.SaveFolders, new Hasher(files), files, _world.Backup.Clock);
        return (verifier, manifest, staging);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-134")]
    public async Task A_staging_tree_equal_to_the_manifest_passes_a_time_within_2_s_passes_and_a_wrong_time_or_wrong_byte_fails()
    {
        (ExtractionVerifier verifier, Manifest manifest, string staging) = await StageAsync();
        string slot = Path.Combine(staging, "slot.dat");
        DateTime slotTime = manifest.Files.Single(file => file.Path == "slot.dat").LastWriteUtc;

        Assert.True((await verifier.VerifyAsync(staging, manifest, Ct)).IsSuccess);

        File.SetLastWriteTimeUtc(slot, slotTime.AddSeconds(1));
        Assert.True((await verifier.VerifyAsync(staging, manifest, Ct)).IsSuccess);

        File.SetLastWriteTimeUtc(slot, slotTime.AddSeconds(-3));
        Result<bool> late = await verifier.VerifyAsync(staging, manifest, Ct);
        Assert.Equal(ErrorCode.VerificationFailed, late.Error!.Code);
        Assert.Contains("slot.dat", late.Error.Detail, StringComparison.Ordinal);

        // One flipped byte of equal length and an unchanged time: only the hash can tell.
        await File.WriteAllTextAsync(slot, "first-bytez", Ct);
        File.SetLastWriteTimeUtc(slot, slotTime);
        Result<bool> flipped = await verifier.VerifyAsync(staging, manifest, Ct);
        Assert.Equal(ErrorCode.VerificationFailed, flipped.Error!.Code);
        Assert.Contains("SHA-256", flipped.Error.Detail, StringComparison.Ordinal);
    }
}
