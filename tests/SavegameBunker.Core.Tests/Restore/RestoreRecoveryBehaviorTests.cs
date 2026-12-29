using System.IO.Compression;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Paths;
using SavegameBunker.Core.Restore;
using SavegameBunker.Core.Tests.Backup;
using SavegameBunker.Core.Tests.Catalog;
using SavegameBunker.Core.Tests.Faults;
using System.Reflection;

namespace SavegameBunker.Core.Tests.Restore;

public sealed partial class RestoreRecoveryTests
{
    [Fact]
    [Trait("Behavior", "BHV-RESTORE-111")]
    public async Task Silent_rows_leave_the_disk_as_the_tables_last_step_and_delete_the_journal()
    {
        await AssertSilentAsync(new SceneLayout(true, false, false, false), liveExistedBefore: false, safety: false, SilentAction.DiscardJournal, targetRemains: true);
        await AssertSilentAsync(new SceneLayout(true, false, true, false), liveExistedBefore: false, safety: false, SilentAction.CleanStaging, targetRemains: true);
        await AssertSilentAsync(new SceneLayout(false, false, true, false), liveExistedBefore: false, safety: false, SilentAction.CleanStaging, targetRemains: false);
        await AssertSilentAsync(new SceneLayout(false, false, false, false), liveExistedBefore: false, safety: false, SilentAction.DiscardJournal, targetRemains: false);

        RecoveryScene coveredOld = await _world.ArrangeAsync(new SceneLayout(true, true, false, false), true, true);
        await AssertRunSilentAsync(coveredOld, SilentAction.CleanLeftover, RecoveryRow.OldLeftAfterSwap);

        Dictionary<string, string> subset = new(StringComparer.Ordinal) { ["slot.dat"] = "old-saves" };
        RecoveryScene halfTrash = await _world.ArrangeAsync(new SceneLayout(true, false, false, true), true, true, trashFiles: subset);
        RecoveryAssessment half = await AssessAsync(halfTrash);
        Assert.Equal(AsideCoverage.Covered, half.Facts.Coverage);
        await AssertRunSilentAsync(halfTrash, SilentAction.CleanLeftover, RecoveryRow.TrashLeftAfterSwap, half);

        EngineServices engine = _world.Engine();
        string id = Guid.NewGuid().ToString("N");
        JournalEntry torn = await RecoveryWorld.WriteRefusedAsync(engine, id + ".json.tmp", "{");
        RecoveryAssessment unpublished = await engine.Recovery.AssessAsync(torn, null, Ct);
        Assert.Equal(SilentAction.DeleteUnpublishedJournal, unpublished.Decision.Silent);
        Assert.IsType<RecoveryCompleted>(await engine.Recovery.ExecuteAsync(unpublished, null, null, Ct));
        Assert.False(File.Exists(torn.Path));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-112")]
    public async Task A_safety_archive_that_is_not_verified_only_changes_the_sentence_and_never_deletes()
    {
        await AssertNotVerifiedAsync(async scene => File.Delete(scene.SafetyArchive!), SafetyArchiveState.Missing);
        await AssertNotVerifiedAsync(_ =>
        {
            Directory.Move(_world.Backup.BackupFolder, _world.Backup.BackupFolder + "-gone-" + Guid.NewGuid().ToString("N"));
            return Task.CompletedTask;
        }, SafetyArchiveState.VolumeNotFound);
        await AssertNotVerifiedAsync(async scene =>
        {
            byte[] bytes = await File.ReadAllBytesAsync(scene.SafetyArchive!, Ct);
            bytes[bytes.Length / 2] ^= 0x5A;
            await File.WriteAllBytesAsync(scene.SafetyArchive!, bytes, Ct);
        }, SafetyArchiveState.Corrupt);

        RecoveryScene oldOnly = await _world.ArrangeAsync(new SceneLayout(false, true, false, false), true, true);
        Directory.Move(_world.Backup.BackupFolder, _world.Backup.BackupFolder + "-gone");
        RecoveryAssessment putBack = await AssessAsync(oldOnly);
        Assert.Equal(RecoveryRow.OldOnly, putBack.Decision.Row);
        Assert.Equal(SafetyArchiveState.VolumeNotFound, putBack.Facts.Safety);
        Assert.False(putBack.Decision.PreviousSavesAreSafe);
        Assert.Equal([RecoveryChoice.PutOldBack, RecoveryChoice.KeepFolders], putBack.Decision.Choices);
        Assert.Equal(PutOldBackSource.OldFolder, putBack.Decision.PutOldBackFrom);
        RecoveryCompleted restored = Assert.IsType<RecoveryCompleted>(
            await oldOnly.Engine.Recovery.ExecuteAsync(putBack, RecoveryChoice.PutOldBack, null, Ct));
        Assert.Null(restored.LeftoverPath);
        Assert.Equal("old-saves", await File.ReadAllTextAsync(Path.Combine(oldOnly.Plan.Target, "slot.dat"), Ct));
        Assert.False(Directory.Exists(oldOnly.Plan.Old));
        Assert.Empty(Journals(oldOnly));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-112")]
    public async Task A_locked_safety_archive_is_Unavailable_and_deletes_nothing()
    {
        RequireFileLock();
        RecoveryScene scene = await _world.ArrangeAsync(new SceneLayout(true, true, false, false), true, true);
        using FileStream hold = new(scene.SafetyArchive!, FileMode.Open, FileAccess.Read, FileShare.None);
        Task<RecoveryAssessment> pending = scene.Engine.Recovery.AssessAsync(scene.Entry, null, Ct);
        await CatalogWorld.AdvanceUntilCompletedAsync(_world.Backup.Clock, pending, Ct);
        RecoveryAssessment assessment = await pending;

        Assert.Equal(SafetyArchiveState.Unavailable, assessment.Facts.Safety);
        Assert.Equal(AsideCoverage.NotChecked, assessment.Facts.Coverage);
        Assert.False(assessment.Decision.PreviousSavesAreSafe);
        Assert.Equal([RecoveryChoice.KeepFolders], assessment.Decision.Choices);
        Assert.True(Directory.Exists(scene.Plan.Old));
        Assert.Single(Journals(scene));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-112")]
    public async Task A_safety_archive_path_that_cannot_be_opened_is_Unavailable_not_Missing()
    {
        RecoveryScene scene = await _world.ArrangeAsync(new SceneLayout(true, true, false, false), true, true);
        // A directory at the path: something is there, but it cannot be opened as a file.
        File.Delete(scene.SafetyArchive!);
        Directory.CreateDirectory(scene.SafetyArchive!);

        RecoveryAssessment assessment = await AssessAsync(scene);

        Assert.Equal(SafetyArchiveState.Unavailable, assessment.Facts.Safety);
        Assert.Equal([RecoveryChoice.KeepFolders], assessment.Decision.Choices);
        Assert.True(Directory.Exists(scene.Plan.Old));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-140")]
    public async Task A_safety_archive_of_another_game_is_Corrupt()
    {
        EngineServices engine = _world.Engine();
        CatalogLoad both = await _world.Backup.LoadAsync(RecoveryWorld.Game, "beta");
        string beta = await _world.BackupContentAsync(engine, both, "beta", RecoveryWorld.OldFiles);
        RecoveryScene scene = await _world.ArrangeAsync(
            new SceneLayout(true, true, false, false),
            true,
            safety: false,
            engine: engine,
            safetyArchive: beta);
        RecoveryAssessment assessment = await AssessAsync(scene);

        Assert.Equal(SafetyArchiveState.Corrupt, assessment.Facts.Safety);
        Assert.Equal(AsideCoverage.NotChecked, assessment.Facts.Coverage);
        Assert.False(assessment.Decision.PreviousSavesAreSafe);
        Assert.Equal([RecoveryChoice.KeepFolders], assessment.Decision.Choices);
        Assert.True(Directory.Exists(scene.Plan.Old));
        Assert.Single(Journals(scene));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-113")]
    public async Task Rows_the_swap_never_produces_end_in_KeepFolders_and_nothing_else()
    {
        await AssertKeepOnlyAsync(new SceneLayout(true, true, true, false), RecoveryRow.LiveRecreatedMidSwap);
        await AssertKeepOnlyAsync(new SceneLayout(true, true, false, true), RecoveryRow.OldAndTrash);
        await AssertKeepOnlyAsync(new SceneLayout(false, true, false, true), RecoveryRow.OldAndTrash);
        await AssertKeepOnlyAsync(new SceneLayout(true, false, true, true), RecoveryRow.Unexpected);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-119")]
    public async Task KeepFolders_deletes_only_the_journal_and_any_other_choice_is_a_caller_bug()
    {
        RecoveryScene live = await _world.ArrangeAsync(new SceneLayout(true, true, true, false), true, true);
        SortedDictionary<string, string?> before = RecoveryWorld.Tree(live.Plan.Target);
        RecoveryAssessment assessment = await AssessAsync(live);
        Assert.Equal([RecoveryChoice.KeepFolders], assessment.Decision.Choices);
        await Assert.ThrowsAsync<ArgumentException>(() => live.Engine.Recovery.ExecuteAsync(assessment, RecoveryChoice.FinishRestore, null, Ct));
        Assert.IsType<RecoveryCompleted>(await live.Engine.Recovery.ExecuteAsync(assessment, RecoveryChoice.KeepFolders, null, Ct));
        Assert.Equal(before, RecoveryWorld.Tree(live.Plan.Target));
        Assert.True(Directory.Exists(live.Plan.Old));
        Assert.True(Directory.Exists(live.Plan.Staging));
        Assert.Empty(Journals(live));

        RecoveryScene valid = await _world.ArrangeAsync(new SceneLayout(true, false, false, false), false, false);
        byte[] validBytes = await File.ReadAllBytesAsync(valid.Entry.Path, Ct);
        JournalEntry torn = await RecoveryWorld.WriteRefusedAsync(valid.Engine, Guid.NewGuid().ToString("N") + ".json", "{");
        RecoveryAssessment unreadable = await valid.Engine.Recovery.AssessAsync(torn, null, Ct);
        Assert.Equal(RecoveryRow.JournalUnreadable, unreadable.Decision.Row);
        Assert.Equal([RecoveryChoice.KeepFolders], unreadable.Decision.Choices);
        Assert.IsType<RecoveryCompleted>(await valid.Engine.Recovery.ExecuteAsync(unreadable, RecoveryChoice.KeepFolders, null, Ct));
        Assert.Equal(validBytes, await File.ReadAllBytesAsync(valid.Entry.Path, Ct));
        Assert.False(File.Exists(torn.Path));

        RecoveryScene first = await _world.ArrangeAsync(new SceneLayout(true, false, false, false), false, false);
        JournalEntry second = await RecoveryWorld.PublishConflictAsync(first);
        byte[] secondBytes = await File.ReadAllBytesAsync(second.Path, Ct);
        RecoveryAssessment conflict = await first.Engine.Recovery.AssessAsync(
            (await first.Engine.Journals.ListAsync(Ct)).Entries.Single(entry => entry.Path == first.Entry.Path),
            null,
            Ct);
        Assert.Equal(JournalCondition.Conflicting, conflict.Entry.Condition);
        Assert.Equal([RecoveryChoice.KeepFolders], conflict.Decision.Choices);
        Assert.IsType<RecoveryCompleted>(await first.Engine.Recovery.ExecuteAsync(conflict, RecoveryChoice.KeepFolders, null, Ct));
        Assert.Equal(secondBytes, await File.ReadAllBytesAsync(second.Path, Ct));
        Assert.False(File.Exists(first.Entry.Path));

        RecoveryScene missing = await _world.ArrangeAsync(new SceneLayout(true, false, false, true), true, true);
        File.Delete(missing.SafetyArchive!);
        RecoveryAssessment trash = await AssessAsync(missing);
        Assert.Equal([RecoveryChoice.KeepFolders], trash.Decision.Choices);
        SortedDictionary<string, string?> trashBefore = RecoveryWorld.Tree(missing.Plan.Trash);
        Assert.IsType<RecoveryCompleted>(await missing.Engine.Recovery.ExecuteAsync(trash, RecoveryChoice.KeepFolders, null, Ct));
        Assert.Equal(trashBefore, RecoveryWorld.Tree(missing.Plan.Trash));
        await Assert.ThrowsAsync<ArgumentException>(() => missing.Engine.Recovery.ExecuteAsync(trash, RecoveryChoice.FinishRestore, null, Ct));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-119")]
    public async Task A_parent_that_cannot_be_read_offers_only_KeepFolders()
    {
        RecoveryScene scene = await _world.ArrangeAsync(new SceneLayout(true, false, false, false), false, false);
        string parent = Path.GetDirectoryName(scene.Plan.Target)!;
        using (SnapshotWalkerTests.DenyRead(parent))
        {
            RecoveryAssessment assessment = await AssessAsync(scene);
            Assert.Equal(RecoveryRow.CannotObserve, assessment.Decision.Row);
            Assert.Equal([RecoveryChoice.KeepFolders], assessment.Decision.Choices);
            Assert.IsType<RecoveryCompleted>(await scene.Engine.Recovery.ExecuteAsync(assessment, RecoveryChoice.KeepFolders, null, Ct));
        }

        Assert.True(Directory.Exists(scene.Plan.Target));
        Assert.Empty(Journals(scene));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-114")]
    public async Task A_disk_that_changed_since_the_assessment_is_not_acted_on()
    {
        RecoveryScene removed = await _world.MidSwapAsync();
        RecoveryAssessment assessed = await AssessAsync(removed);
        Directory.Delete(removed.Plan.Old, recursive: true);
        Assert.IsType<RecoveryStateChanged>(await removed.Engine.Recovery.ExecuteAsync(assessed, RecoveryChoice.FinishRestore, null, Ct));
        Assert.Single(Journals(removed));
        Assert.True(Directory.Exists(removed.Plan.Staging));
        Assert.False(Directory.Exists(removed.Plan.Target));

        RecoveryScene touched = await _world.MidSwapAsync();
        RecoveryAssessment seen = await AssessAsync(touched);
        File.SetLastWriteTimeUtc(touched.SafetyArchive!, DateTime.UtcNow.AddHours(5));
        Assert.IsType<RecoveryStateChanged>(await touched.Engine.Recovery.ExecuteAsync(seen, RecoveryChoice.FinishRestore, null, Ct));
        Assert.Single(Journals(touched));
        Assert.True(Directory.Exists(touched.Plan.Old));
        Assert.False(Directory.Exists(touched.Plan.Target));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-115")]
    public void RestoreRecovery_constructor_and_fields_include_no_catalog_type()
    {
        string[] forbidden = ["CatalogService", "CatalogLoad", "PathResolver", "IPathCanonicalizer"];
        Type type = typeof(RestoreRecovery);
        List<string> found = [];
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        foreach (ConstructorInfo ctor in type.GetConstructors(flags))
        {
            foreach (ParameterInfo parameter in ctor.GetParameters())
            {
                if (Array.IndexOf(forbidden, parameter.ParameterType.Name) >= 0)
                {
                    found.Add("ctor " + parameter.ParameterType.Name);
                }
            }
        }

        foreach (FieldInfo field in type.GetFields(flags))
        {
            if (Array.IndexOf(forbidden, field.FieldType.Name) >= 0)
            {
                found.Add("field " + field.Name);
            }
        }

        Assert.Empty(found);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-116")]
    public async Task Open_folder_is_the_target_when_it_exists_its_parent_otherwise_and_the_journals_folder_for_an_unreadable_journal()
    {
        RecoveryScene present = await _world.ArrangeAsync(new SceneLayout(true, false, false, false), false, false);
        Assert.Equal(present.Plan.Target, (await AssessAsync(present)).OpenFolderPath);

        RecoveryScene absent = await _world.ArrangeAsync(new SceneLayout(false, true, false, false), true, true);
        Assert.Equal(Path.GetDirectoryName(absent.Plan.Target), (await AssessAsync(absent)).OpenFolderPath);

        JournalEntry torn = await RecoveryWorld.WriteRefusedAsync(_world.Engine(), Guid.NewGuid().ToString("N") + ".json", "{");
        RecoveryAssessment unreadable = await _world.Engine().Recovery.AssessAsync(torn, null, Ct);
        Assert.Equal(unreadable.Entry.Path[..^Path.GetFileName(unreadable.Entry.Path).Length].TrimEnd(Path.DirectorySeparatorChar), unreadable.OpenFolderPath);
        Assert.Equal(_world.Engine().Journals.Folder, unreadable.OpenFolderPath);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-139")]
    public async Task Coverage_is_by_content_against_the_verified_safety_manifest()
    {
        Dictionary<string, string> extra = new(RecoveryWorld.OldFiles, StringComparer.Ordinal) { ["late.dat"] = "late" };
        RecoveryScene late = await _world.ArrangeAsync(new SceneLayout(true, true, false, false), true, true, oldFiles: extra);
        RecoveryAssessment uncovered = await AssessAsync(late);
        Assert.Equal(AsideCoverage.NotCovered, uncovered.Facts.Coverage);
        Assert.Equal([RecoveryChoice.KeepFolders], uncovered.Decision.Choices);
        Assert.True(File.Exists(Path.Combine(late.Plan.Old, "late.dat")));
        Assert.Single(Journals(late));

        Dictionary<string, string> subset = new(StringComparer.Ordinal) { ["slot.dat"] = "old-saves" };
        RecoveryScene half = await _world.ArrangeAsync(new SceneLayout(true, false, false, true), true, true, trashFiles: subset);
        RecoveryAssessment covered = await AssessAsync(half);
        Assert.Equal(AsideCoverage.Covered, covered.Facts.Coverage);
        Assert.Equal(SilentAction.CleanLeftover, covered.Decision.Silent);

        RecoveryScene missing = await _world.ArrangeAsync(new SceneLayout(true, true, false, false), true, true, oldFiles: extra);
        File.Delete(missing.SafetyArchive!);
        RecoveryAssessment notVerified = await AssessAsync(missing);
        Assert.Equal(SafetyArchiveState.Missing, notVerified.Facts.Safety);
        Assert.Equal(AsideCoverage.NotChecked, notVerified.Facts.Coverage);
        Assert.False(notVerified.Decision.PreviousSavesAreSafe);
        Assert.Equal([RecoveryChoice.KeepFolders], notVerified.Decision.Choices);
        Assert.IsType<RecoveryCompleted>(await missing.Engine.Recovery.ExecuteAsync(notVerified, RecoveryChoice.KeepFolders, null, Ct));
        Assert.True(File.Exists(Path.Combine(missing.Plan.Old, "late.dat")));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-139")]
    public async Task An_uncovered_file_wins_over_a_file_that_cannot_be_read()
    {
        RequireFileLock();
        RecoveryScene scene = await _world.MidSwapAsync();
        await File.WriteAllTextAsync(Path.Combine(scene.Plan.Old, "slot.dat"), "OLD-saves", Ct);
        using FileStream hold = new(Path.Combine(scene.Plan.Old, "nested", "keep.dat"), FileMode.Open, FileAccess.Read, FileShare.None);
        RecoveryAssessment assessment = await AssessAsync(scene);

        Assert.Equal(AsideCoverage.NotCovered, assessment.Facts.Coverage);
        Assert.Equal([RecoveryChoice.PutOldBack, RecoveryChoice.KeepFolders], assessment.Decision.Choices);
        Assert.DoesNotContain(RecoveryChoice.FinishRestore, assessment.Decision.Choices);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-141")]
    public async Task FinishRestore_at_R3_refuses_staging_whose_bytes_no_longer_match_the_archive()
    {
        RecoveryScene scene = await _world.MidSwapAsync();
        string slot = Path.Combine(scene.Plan.Staging, "slot.dat");
        byte[] bytes = await File.ReadAllBytesAsync(slot, Ct);
        bytes[^1] ^= 0x1;
        await File.WriteAllBytesAsync(slot, bytes, Ct);
        RecoveryAssessment assessment = await AssessAsync(scene);

        RecoveryFailed failed = Assert.IsType<RecoveryFailed>(
            await scene.Engine.Recovery.ExecuteAsync(assessment, RecoveryChoice.FinishRestore, null, Ct));

        Assert.Equal(ErrorCode.VerificationFailed, failed.Error.Code);
        Assert.False(Directory.Exists(scene.Plan.Target));
        Assert.True(Directory.Exists(scene.Plan.Old));
        Assert.True(Directory.Exists(scene.Plan.Staging));
        Assert.Single(Journals(scene));
        RecoveryAssessment again = await AssessAsync(scene);
        Assert.Equal([RecoveryChoice.FinishRestore, RecoveryChoice.PutOldBack, RecoveryChoice.KeepFolders], again.Decision.Choices);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-143")]
    public async Task A_cancel_before_the_first_move_stops_and_a_cancel_after_it_does_not()
    {
        RecoveryScene before = await _world.ArrangeAsync(new SceneLayout(false, true, false, false), true, true);
        RecoveryAssessment assessed = await AssessAsync(before);
        using CancellationTokenSource cancelled = new();
        await cancelled.CancelAsync();
        Assert.IsType<RecoveryCancelled>(await before.Engine.Recovery.ExecuteAsync(assessed, RecoveryChoice.PutOldBack, null, cancelled.Token));
        Assert.False(Directory.Exists(before.Plan.Target));
        Assert.True(Directory.Exists(before.Plan.Old));
        Assert.Single(Journals(before));

        using CancellationTokenSource during = new();
        RecoveryScene scene = await _world.ArrangeAsync(new SceneLayout(false, true, false, false), true, true);
        FaultInjectingFileOperations files = new(new PhysicalFileOperations(_world.Backup.Clock), FaultPlan.CancelAfter(1, during));
        EngineServices engine = _world.Engine(files);
        RecoveryAssessment afterMove = await engine.Recovery.AssessAsync(scene.Entry, null, Ct);
        RecoveryCompleted completed = Assert.IsType<RecoveryCompleted>(
            await engine.Recovery.ExecuteAsync(afterMove, RecoveryChoice.PutOldBack, null, during.Token));
        Assert.Null(completed.LeftoverPath);
        Assert.True(during.IsCancellationRequested);
        Assert.Equal("old-saves", await File.ReadAllTextAsync(Path.Combine(scene.Plan.Target, "slot.dat"), Ct));
        Assert.Empty(Journals(scene));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-143")]
    public async Task A_second_call_does_not_make_a_committed_one_cancellable_again()
    {
        RecoveryScene scene = await _world.ArrangeAsync(new SceneLayout(false, true, true, false), true, true);
        using CancellationTokenSource during = new();
        using CancellationTokenSource cancelled = new();
        await cancelled.CancelAsync();
        EngineServices engine = null!;
        RecoveryAssessment assessed = null!;
        Task<RecoveryOutcome>? second = null;
        // Call 1 moves the old folder back and commits; call 2 deletes the staging folder.
        FaultInjectingFileOperations files = new(new PhysicalFileOperations(_world.Backup.Clock), FaultPlan.RunAfter(2, () =>
        {
            // Another call starts on the same facade while the committed one is running, then its token fires.
            second = engine.Recovery.ExecuteAsync(assessed, RecoveryChoice.PutOldBack, null, cancelled.Token);
            during.Cancel();
        }));
        engine = _world.Engine(files);
        assessed = await engine.Recovery.AssessAsync(scene.Entry, null, Ct);

        RecoveryOutcome first = await engine.Recovery.ExecuteAsync(assessed, RecoveryChoice.PutOldBack, null, during.Token);

        Assert.IsType<RecoveryCancelled>(await second!);
        Assert.IsType<RecoveryCompleted>(first);
        Assert.Empty(Journals(scene));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-143")]
    public async Task Cancelling_during_extraction_of_PutOldBack_leaves_row_R8_and_a_second_run_finishes()
    {
        Dictionary<string, string> big = new(StringComparer.Ordinal) { ["big.dat"] = new string('x', 100_000) };
        RecoveryScene scene = await _world.ArrangeAsync(new SceneLayout(false, false, false, false), true, true, safetyFiles: big);
        RecoveryAssessment assessment = await AssessAsync(scene);
        using CancellationTokenSource cts = new();
        RecoveryOutcome outcome = await scene.Engine.Recovery.ExecuteAsync(assessment, RecoveryChoice.PutOldBack, new CancelOnReport(cts), cts.Token);

        Assert.IsType<RecoveryCancelled>(outcome);
        Assert.Single(Journals(scene));
        RecoveryAssessment again = await AssessAsync(scene);
        Assert.Equal(RecoveryRow.StagingAlone, again.Decision.Row);
        RecoveryCompleted finished = Assert.IsType<RecoveryCompleted>(
            await scene.Engine.Recovery.ExecuteAsync(again, RecoveryChoice.PutOldBack, null, CancellationToken.None));
        Assert.Null(finished.LeftoverPath);
        Assert.Equal(new string('x', 100_000), await File.ReadAllTextAsync(Path.Combine(scene.Plan.Target, "big.dat"), Ct));
        Assert.Empty(Journals(scene));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-143")]
    public async Task PutOldBack_from_the_safety_archive_reports_the_extracted_bytes()
    {
        RecoveryScene scene = await _world.ArrangeAsync(new SceneLayout(false, false, false, false), true, true);
        RecoveryAssessment assessment = await AssessAsync(scene);
        List<long> seen = [];
        Assert.IsType<RecoveryCompleted>(await scene.Engine.Recovery.ExecuteAsync(assessment, RecoveryChoice.PutOldBack, new ListProgress(seen), Ct));

        Manifest manifest = await ManifestOfAsync(scene);
        Assert.NotEmpty(seen);
        Assert.Equal(manifest.Files.Sum(file => file.Length), seen[^1]);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-143")]
    public async Task A_failed_move_in_of_PutOldBack_from_the_archive_leaves_row_R8_and_a_second_run_finishes()
    {
        FaultInjectingFileOperations files = new(new PhysicalFileOperations(_world.Backup.Clock), FaultPlan.FailBefore(3));
        EngineServices acting = _world.Engine(files);
        RecoveryScene scene = await _world.ArrangeAsync(new SceneLayout(false, false, true, false), true, true);
        RecoveryAssessment assessment = await acting.Recovery.AssessAsync(scene.Entry, null, Ct);
        RecoveryFailed failed = Assert.IsType<RecoveryFailed>(await acting.Recovery.ExecuteAsync(assessment, RecoveryChoice.PutOldBack, null, Ct));
        Assert.True(files.Triggered);
        Assert.True(Directory.Exists(scene.Plan.Staging));
        Assert.False(Directory.Exists(scene.Plan.Target));
        Assert.Single(Journals(scene));

        RecoveryAssessment again = await acting.Recovery.AssessAsync(scene.Entry, null, Ct);
        Assert.Equal(RecoveryRow.StagingAlone, again.Decision.Row);
        Assert.IsType<RecoveryCompleted>(await acting.Recovery.ExecuteAsync(again, RecoveryChoice.PutOldBack, null, Ct));
        Assert.Equal("old-saves", await File.ReadAllTextAsync(Path.Combine(scene.Plan.Target, "slot.dat"), Ct));
        Assert.Empty(Journals(scene));
        _ = failed;
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-145")]
    public async Task A_lone_parseable_tmp_journal_is_recovered_by_its_row_and_the_tmp_file_is_deleted()
    {
        RecoveryScene scene = await _world.MidSwapAsync();
        // Re-publish is the .json. Move it back to the tmp name the power loss would have left.
        string tmp = Path.Combine(scene.Engine.Journals.Folder, scene.Plan.RestoreId + ".json.tmp");
        File.Move(scene.Entry.Path, tmp);
        JournalEntry entry = Assert.Single((await scene.Engine.Journals.ListAsync(Ct)).Entries);
        Assert.Equal(JournalCondition.Valid, entry.Condition);
        Assert.EndsWith(".json.tmp", entry.Path, StringComparison.Ordinal);

        RecoveryAssessment assessment = await scene.Engine.Recovery.AssessAsync(entry, null, Ct);
        Assert.Equal(RecoveryRow.MidSwap, assessment.Decision.Row);
        Assert.IsType<RecoveryCompleted>(await scene.Engine.Recovery.ExecuteAsync(assessment, RecoveryChoice.PutOldBack, null, Ct));
        Assert.False(File.Exists(tmp));
        Assert.Equal("old-saves", await File.ReadAllTextAsync(Path.Combine(scene.Plan.Target, "slot.dat"), Ct));
        Assert.Empty(Siblings(scene));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-146")]
    public async Task A_file_written_into_the_aside_folder_after_the_assessment_stops_the_delete()
    {
        RecoveryScene scene = await _world.ArrangeAsync(new SceneLayout(true, true, false, false), true, true);
        RecoveryAssessment assessment = await AssessAsync(scene);
        Assert.Equal(SilentAction.CleanLeftover, assessment.Decision.Silent);
        string late = Path.Combine(scene.Plan.Old, "late.dat");
        await File.WriteAllTextAsync(late, "late", Ct);

        Assert.IsType<RecoveryStateChanged>(await scene.Engine.Recovery.ExecuteAsync(assessment, null, null, Ct));
        Assert.Equal("late", await File.ReadAllTextAsync(late, Ct));
        Assert.Single(Journals(scene));
        RecoveryAssessment again = await AssessAsync(scene);
        Assert.Equal(AsideCoverage.NotCovered, again.Facts.Coverage);
        Assert.Equal([RecoveryChoice.KeepFolders], again.Decision.Choices);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-146")]
    public async Task A_file_written_into_the_old_folder_during_the_staging_check_stops_FinishRestore_before_any_move()
    {
        FaultInjectingFileOperations files = new(
            new PhysicalFileOperations(_world.Backup.Clock),
            FaultPlan.OnRead(string.Empty, () => { }));
        // The prefix is set after the scene exists; build the plan once the staging path is known.
        EngineServices engine = _world.Engine();
        RecoveryScene scene = await _world.MidSwapAsync(engine);
        FaultInjectingFileOperations hooked = new(
            new PhysicalFileOperations(_world.Backup.Clock),
            FaultPlan.OnRead(scene.Plan.Staging, () => File.WriteAllText(Path.Combine(scene.Plan.Old, "late.dat"), "late")));
        EngineServices acting = _world.Engine(hooked);
        RecoveryAssessment assessment = await acting.Recovery.AssessAsync(scene.Entry, null, Ct);
        Assert.Equal(AsideCoverage.Covered, assessment.Facts.Coverage);

        Assert.IsType<RecoveryStateChanged>(await acting.Recovery.ExecuteAsync(assessment, RecoveryChoice.FinishRestore, null, Ct));
        Assert.True(hooked.Triggered);
        Assert.Equal("late", await File.ReadAllTextAsync(Path.Combine(scene.Plan.Old, "late.dat"), Ct));
        Assert.Single(Journals(scene));
        Assert.False(Directory.Exists(scene.Plan.Target));
        Assert.DoesNotContain(hooked.CallLog, call => call.Member == nameof(IFileOperations.MoveDirectoryAsync));
        RecoveryAssessment again = await acting.Recovery.AssessAsync(scene.Entry, null, Ct);
        Assert.Equal([RecoveryChoice.PutOldBack, RecoveryChoice.KeepFolders], again.Decision.Choices);
        _ = files;
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-146")]
    public async Task A_trash_file_rewritten_with_the_same_length_and_its_old_time_is_kept()
    {
        RecoveryScene scene = await _world.ArrangeAsync(new SceneLayout(false, false, false, true), true, true);
        RecoveryAssessment assessment = await AssessAsync(scene);
        Assert.Contains(RecoveryChoice.PutOldBack, assessment.Decision.Choices);
        string slot = Path.Combine(scene.Plan.Trash, "slot.dat");
        DateTime stamp = File.GetLastWriteTimeUtc(slot);
        await File.WriteAllTextAsync(slot, "NEW-saves", Ct);
        File.SetLastWriteTimeUtc(slot, stamp);

        RecoveryCompleted completed = Assert.IsType<RecoveryCompleted>(
            await scene.Engine.Recovery.ExecuteAsync(assessment, RecoveryChoice.PutOldBack, null, Ct));

        Assert.Equal(scene.Plan.Trash, completed.LeftoverPath);
        Assert.Equal("old-saves", await File.ReadAllTextAsync(Path.Combine(scene.Plan.Target, "slot.dat"), Ct));
        Assert.Equal("NEW-saves", await File.ReadAllTextAsync(slot, Ct));
        Assert.Empty(Journals(scene));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-146")]
    public async Task An_aside_file_that_cannot_be_read_at_execution_stops_a_silent_cleanup()
    {
        RequireFileLock();
        RecoveryScene scene = await _world.ArrangeAsync(new SceneLayout(true, true, false, false), true, true);
        RecoveryAssessment assessment = await AssessAsync(scene);
        Assert.Equal(SilentAction.CleanLeftover, assessment.Decision.Silent);
        string held = Path.Combine(scene.Plan.Old, "slot.dat");
        using FileStream hold = new(held, FileMode.Open, FileAccess.Read, FileShare.None);
        Assert.IsType<RecoveryStateChanged>(await scene.Engine.Recovery.ExecuteAsync(assessment, null, null, Ct));
        RecoveryAssessment again = await AssessAsync(scene);
        Assert.Equal(AsideCoverage.NotChecked, again.Facts.Coverage);
        Assert.Equal([RecoveryChoice.KeepFolders], again.Decision.Choices);
        Assert.Single(Journals(scene));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-146")]
    public async Task An_unreadable_old_folder_is_not_deleted_when_FinishRestore_keeps_it()
    {
        RequireFileLock();
        FaultInjectingFileOperations files = new(new PhysicalFileOperations(_world.Backup.Clock), FaultPlan.None);
        EngineServices engine = _world.Engine(files);
        RecoveryScene scene = await _world.MidSwapAsync(engine);
        string heldPath = Path.Combine(scene.Plan.Old, "slot.dat");
        byte[] before = await File.ReadAllBytesAsync(heldPath, Ct);
        using FileStream hold = new(heldPath, FileMode.Open, FileAccess.Read, FileShare.None);
        RecoveryAssessment assessment = await engine.Recovery.AssessAsync(scene.Entry, null, Ct);
        Assert.Equal([RecoveryChoice.FinishRestore, RecoveryChoice.PutOldBack, RecoveryChoice.KeepFolders], assessment.Decision.Choices);
        Assert.Equal(AsideCoverage.NotChecked, assessment.Facts.Coverage);

        RecoveryCompleted completed = Assert.IsType<RecoveryCompleted>(
            await engine.Recovery.ExecuteAsync(assessment, RecoveryChoice.FinishRestore, null, Ct));

        Assert.Equal(scene.Plan.Old, completed.LeftoverPath);
        Assert.Equal(RecoveryWorld.NewFiles["slot.dat"], await File.ReadAllTextAsync(Path.Combine(scene.Plan.Target, "slot.dat"), Ct));
        await hold.DisposeAsync();
        Assert.Equal(before, await File.ReadAllBytesAsync(heldPath, Ct));
        Assert.DoesNotContain(
            files.CallLog,
            call => call.Member is nameof(IFileOperations.DeleteDirectoryAsync) or nameof(IFileOperations.MoveDirectoryAsync)
                && call.Paths.Any(path => Same(path, scene.Plan.Old)));
        Assert.Empty(Journals(scene));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-148")]
    public async Task FinishRestore_without_proof_keeps_the_old_folder_and_names_it()
    {
        await AssertFinishKeepsOldAsync(scene =>
        {
            File.Delete(scene.SafetyArchive!);
            return Task.CompletedTask;
        });
        await AssertFinishKeepsOldAsync(scene =>
        {
            _ = scene;
            Directory.Move(_world.Backup.BackupFolder, _world.Backup.BackupFolder + "-gone-" + Guid.NewGuid().ToString("N"));
            return Task.CompletedTask;
        }, parkRestore: true);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-148")]
    public async Task PutOldBack_at_R3_puts_the_old_folder_back_and_deletes_staging()
    {
        RecoveryScene scene = await _world.MidSwapAsync();
        RecoveryAssessment assessment = await AssessAsync(scene);
        Assert.IsType<RecoveryCompleted>(await scene.Engine.Recovery.ExecuteAsync(assessment, RecoveryChoice.PutOldBack, null, Ct));
        Assert.Equal("old-saves", await File.ReadAllTextAsync(Path.Combine(scene.Plan.Target, "slot.dat"), Ct));
        Assert.Empty(Siblings(scene));
        Assert.Empty(Journals(scene));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-148")]
    public async Task PutOldBack_from_a_verified_archive_leaves_exactly_that_content()
    {
        foreach (SceneLayout layout in new[] { new SceneLayout(false, false, true, false), new SceneLayout(false, false, false, false) })
        {
            RecoveryScene scene = await _world.ArrangeAsync(layout, true, true);
            RecoveryAssessment assessment = await AssessAsync(scene);
            Assert.Equal(PutOldBackSource.SafetyArchive, assessment.Decision.PutOldBackFrom);
            Assert.IsType<RecoveryCompleted>(await scene.Engine.Recovery.ExecuteAsync(assessment, RecoveryChoice.PutOldBack, null, Ct));
            Assert.Equal("old-saves", await File.ReadAllTextAsync(Path.Combine(scene.Plan.Target, "slot.dat"), Ct));
            Assert.Equal("kept", await File.ReadAllTextAsync(Path.Combine(scene.Plan.Target, "nested", "keep.dat"), Ct));
            Manifest manifest = await ManifestOfAsync(scene);
            foreach (ManifestFile file in manifest.Files)
            {
                string path = Path.Combine(scene.Plan.Target, file.Path.Replace('/', Path.DirectorySeparatorChar));
                Assert.Equal(file.LastWriteUtc, File.GetLastWriteTimeUtc(path));
            }

            Assert.Empty(Siblings(scene));
            Assert.Empty(Journals(scene));
        }

        RecoveryScene trash = await _world.ArrangeAsync(new SceneLayout(false, false, false, true), true, true);
        RecoveryAssessment covered = await AssessAsync(trash);
        Assert.Contains(RecoveryChoice.PutOldBack, covered.Decision.Choices);
        Assert.IsType<RecoveryCompleted>(await trash.Engine.Recovery.ExecuteAsync(covered, RecoveryChoice.PutOldBack, null, Ct));
        Assert.Equal("old-saves", await File.ReadAllTextAsync(Path.Combine(trash.Plan.Target, "slot.dat"), Ct));
        Assert.Empty(Siblings(trash));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-148")]
    public async Task An_uncovered_trash_and_an_unverified_archive_offer_only_KeepFolders_at_R10()
    {
        Dictionary<string, string> extra = new(RecoveryWorld.OldFiles, StringComparer.Ordinal) { ["late.dat"] = "late" };
        RecoveryScene uncovered = await _world.ArrangeAsync(new SceneLayout(false, false, false, true), true, true, trashFiles: extra);
        RecoveryAssessment late = await AssessAsync(uncovered);
        Assert.Equal([RecoveryChoice.KeepFolders], late.Decision.Choices);

        RecoveryScene missing = await _world.ArrangeAsync(new SceneLayout(false, false, false, true), true, true);
        File.Delete(missing.SafetyArchive!);
        Assert.Equal([RecoveryChoice.KeepFolders], (await AssessAsync(missing)).Decision.Choices);

        RecoveryScene corrupt = await _world.ArrangeAsync(new SceneLayout(false, false, false, true), true, true);
        byte[] bytes = await File.ReadAllBytesAsync(corrupt.SafetyArchive!, Ct);
        bytes[bytes.Length / 2] ^= 0x5A;
        await File.WriteAllBytesAsync(corrupt.SafetyArchive!, bytes, Ct);
        Assert.Equal([RecoveryChoice.KeepFolders], (await AssessAsync(corrupt)).Decision.Choices);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-148")]
    public async Task PutOldBack_at_R10_deletes_the_trash_only_after_the_move_in()
    {
        FaultInjectingFileOperations extract = new(new PhysicalFileOperations(_world.Backup.Clock), FaultPlan.FailBefore(1));
        EngineServices extractEngine = _world.Engine(extract);
        RecoveryScene blocked = await _world.ArrangeAsync(new SceneLayout(false, false, false, true), true, true);
        SortedDictionary<string, string?> trashBefore = RecoveryWorld.Tree(blocked.Plan.Trash);
        RecoveryAssessment first = await extractEngine.Recovery.AssessAsync(blocked.Entry, null, Ct);
        Assert.IsType<RecoveryFailed>(await extractEngine.Recovery.ExecuteAsync(first, RecoveryChoice.PutOldBack, null, Ct));
        Assert.Equal(trashBefore, RecoveryWorld.Tree(blocked.Plan.Trash));
        Assert.Single(Journals(blocked));
        File.Delete(blocked.SafetyArchive!);
        RecoveryAssessment afterLoss = await extractEngine.Recovery.AssessAsync(blocked.Entry, null, Ct);
        Assert.Equal([RecoveryChoice.KeepFolders], afterLoss.Decision.Choices);
        Assert.Equal(trashBefore, RecoveryWorld.Tree(blocked.Plan.Trash));

        FaultInjectingFileOperations move = new(new PhysicalFileOperations(_world.Backup.Clock), FaultPlan.FailBefore(2));
        EngineServices moveEngine = _world.Engine(move);
        RecoveryScene stopped = await _world.ArrangeAsync(new SceneLayout(false, false, false, true), true, true);
        RecoveryAssessment mid = await moveEngine.Recovery.AssessAsync(stopped.Entry, null, Ct);
        Assert.IsType<RecoveryFailed>(await moveEngine.Recovery.ExecuteAsync(mid, RecoveryChoice.PutOldBack, null, Ct));
        Assert.True(Directory.Exists(stopped.Plan.Staging));
        Assert.True(Directory.Exists(stopped.Plan.Trash));
        RecoveryAssessment resumed = await moveEngine.Recovery.AssessAsync(stopped.Entry, null, Ct);
        Assert.Equal(RecoveryRow.TrashAlone, resumed.Decision.Row);
        Assert.Equal([RecoveryChoice.PutOldBack, RecoveryChoice.KeepFolders], resumed.Decision.Choices);
        Assert.IsType<RecoveryCompleted>(await moveEngine.Recovery.ExecuteAsync(resumed, RecoveryChoice.PutOldBack, null, Ct));
        Assert.Empty(Journals(stopped));
        Assert.False(Directory.Exists(stopped.Plan.Trash));

        FaultInjectingFileOperations log = new(new PhysicalFileOperations(_world.Backup.Clock), FaultPlan.None);
        EngineServices logging = _world.Engine(log);
        RecoveryScene success = await _world.ArrangeAsync(new SceneLayout(false, false, false, true), true, true);
        RecoveryAssessment shown = await logging.Recovery.AssessAsync(success.Entry, null, Ct);
        Assert.IsType<RecoveryCompleted>(await logging.Recovery.ExecuteAsync(shown, RecoveryChoice.PutOldBack, null, Ct));
        int moveAt = log.CallLog.First(call => call.Member == nameof(IFileOperations.MoveDirectoryAsync)).Index;
        int deleteAt = log.CallLog.First(call => call.Member == nameof(IFileOperations.DeleteDirectoryAsync) && call.Paths.Any(path => Same(path, success.Plan.Trash))).Index;
        Assert.True(moveAt < deleteAt);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-148")]
    public async Task A_failed_trash_delete_names_the_leftover_and_a_failed_move_keeps_the_journal()
    {
        FaultInjectingFileOperations delete = new(new PhysicalFileOperations(_world.Backup.Clock), FaultPlan.FailBefore(1));
        EngineServices deleteEngine = _world.Engine(delete);
        RecoveryScene trash = await _world.ArrangeAsync(new SceneLayout(true, false, false, true), true, true);
        RecoveryAssessment cleanup = await deleteEngine.Recovery.AssessAsync(trash.Entry, null, Ct);
        Assert.Equal(SilentAction.CleanLeftover, cleanup.Decision.Silent);
        RecoveryCompleted completed = Assert.IsType<RecoveryCompleted>(await deleteEngine.Recovery.ExecuteAsync(cleanup, null, null, Ct));
        Assert.Equal(trash.Plan.Trash, completed.LeftoverPath);
        Assert.True(Directory.Exists(trash.Plan.Trash));
        Assert.Empty(Journals(trash));

        FaultInjectingFileOperations move = new(new PhysicalFileOperations(_world.Backup.Clock), FaultPlan.FailBefore(1));
        EngineServices moveEngine = _world.Engine(move);
        RecoveryScene oldOnly = await _world.ArrangeAsync(new SceneLayout(false, true, false, false), true, true);
        RecoveryAssessment put = await moveEngine.Recovery.AssessAsync(oldOnly.Entry, null, Ct);
        Assert.IsType<RecoveryFailed>(await moveEngine.Recovery.ExecuteAsync(put, RecoveryChoice.PutOldBack, null, Ct));
        Assert.True(Directory.Exists(oldOnly.Plan.Old));
        Assert.False(Directory.Exists(oldOnly.Plan.Target));
        Assert.Single(Journals(oldOnly));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-149")]
    public async Task A_failed_rename_to_trash_after_the_restore_is_complete_names_the_leftover_and_ends_the_journal()
    {
        FaultInjectingFileOperations silent = new(new PhysicalFileOperations(_world.Backup.Clock), FaultPlan.FailBefore(1));
        EngineServices silentEngine = _world.Engine(silent);
        RecoveryScene swapped = await _world.ArrangeAsync(new SceneLayout(true, true, false, false), true, true);
        RecoveryAssessment cleanup = await silentEngine.Recovery.AssessAsync(swapped.Entry, null, Ct);
        Assert.Equal(SilentAction.CleanLeftover, cleanup.Decision.Silent);
        RecoveryCompleted cleaned = Assert.IsType<RecoveryCompleted>(await silentEngine.Recovery.ExecuteAsync(cleanup, null, null, Ct));
        Assert.Equal(swapped.Plan.Old, cleaned.LeftoverPath);
        Assert.True(Directory.Exists(swapped.Plan.Old));
        Assert.Empty(Journals(swapped));

        FaultInjectingFileOperations finish = new(new PhysicalFileOperations(_world.Backup.Clock), FaultPlan.FailBefore(2));
        EngineServices finishEngine = _world.Engine(finish);
        RecoveryScene mid = await _world.ArrangeAsync(
            new SceneLayout(false, true, true, false), true, true, extractStaging: true);
        RecoveryAssessment shown = await finishEngine.Recovery.AssessAsync(mid.Entry, null, Ct);
        Assert.Equal(AsideCoverage.Covered, shown.Facts.Coverage);
        RecoveryCompleted finished = Assert.IsType<RecoveryCompleted>(
            await finishEngine.Recovery.ExecuteAsync(shown, RecoveryChoice.FinishRestore, null, Ct));
        Assert.Equal(mid.Plan.Old, finished.LeftoverPath);
        Assert.True(Directory.Exists(mid.Plan.Target));
        Assert.True(Directory.Exists(mid.Plan.Old));
        Assert.Empty(Journals(mid));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-150")]
    public async Task A_file_the_safety_copy_lacks_stays_not_covered_beside_an_entry_the_walk_leaves_out()
    {
        RecoveryScene scene = await _world.MidSwapAsync();
        RecoveryWorld.WriteTree(scene.Plan.Old, new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [".savegamebunker/note.dat"] = "left out",
            ["late.dat"] = "late",
        });

        RecoveryAssessment assessment = await AssessAsync(scene);

        Assert.Equal(AsideCoverage.NotCovered, assessment.Facts.Coverage);
        Assert.DoesNotContain(RecoveryChoice.FinishRestore, assessment.Decision.Choices);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-151")]
    public async Task KeepFolders_keeps_a_journal_that_can_be_read_now()
    {
        RequireFileLock();
        RecoveryScene scene = await _world.MidSwapAsync();
        RecoveryAssessment assessment;
        using (FileStream hold = new(scene.Entry.Path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            JournalEntry held = Assert.Single((await scene.Engine.Journals.ListAsync(Ct)).Entries);
            assessment = await scene.Engine.Recovery.AssessAsync(held, null, Ct);
        }

        Assert.IsType<RecoveryStateChanged>(
            await scene.Engine.Recovery.ExecuteAsync(assessment, RecoveryChoice.KeepFolders, null, Ct));
        Assert.True(File.Exists(scene.Entry.Path));
    }

    [Theory]
    [Trait("Behavior", "BHV-RESTORE-152")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task An_interrupted_restore_blocks_a_target_that_contains_it_or_lies_inside_it(bool outer)
    {
        RecoveryScene scene = await _world.MidSwapAsync();
        string other = outer ? Path.GetDirectoryName(scene.Plan.Target)! : Path.Combine(scene.Plan.Target, "profile");

        Assert.Equal(JournalBlock.OpenJournal, await scene.Engine.Journals.CheckTargetAsync(other, Ct));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Behavior", "BHV-RESTORE-160")]
    public async Task An_interrupted_restore_of_a_v1_backup_with_a_stale_list_is_finished_only_from_an_intact_staging_folder(bool damaged)
    {
        int movedAside = await MovedAsideIndexAsync();
        using RestoreWorld world = new();
        (CatalogLoad load, StoredArchive archive) = await StaleReadyAsync(world);
        string target = world.Backup.SaveFolder(Listed);
        SortedDictionary<string, string?> saves = RestoreWorld.TreeOf(target);
        FaultInjectingFileOperations files = new(new PhysicalFileOperations(world.Backup.Clock), FaultPlan.CrashAfter(movedAside));

        await Record.ExceptionAsync(() => RestoreWorld.RestoreAsync(world.Backup.Engine(files), load, archive));

        Assert.True(files.Triggered);
        Assert.False(Directory.Exists(target));
        EngineServices engine = world.Backup.Engine();
        JournalEntry entry = Assert.Single((await engine.Journals.ListAsync(Ct)).Entries);
        RecoveryAssessment assessment = await engine.Recovery.AssessAsync(entry, null, Ct);
        Assert.Equal(RecoveryRow.MidSwap, assessment.Decision.Row);
        Assert.Contains(RecoveryChoice.FinishRestore, assessment.Decision.Choices);
        RestorePlan plan = entry.Plan!;
        if (damaged)
        {
            string staged = Path.Combine(plan.Staging, "slot1.sav");
            byte[] bytes = await File.ReadAllBytesAsync(staged, Ct);
            bytes[^1] ^= 0x1;
            await File.WriteAllBytesAsync(staged, bytes, Ct);
        }

        RecoveryOutcome finish = await engine.Recovery.ExecuteAsync(assessment, RecoveryChoice.FinishRestore, null, Ct);

        SortedDictionary<string, string?> expected = saves;
        if (damaged)
        {
            Assert.Equal(ErrorCode.VerificationFailed, Assert.IsType<RecoveryFailed>(finish).Error.Code);
            Assert.False(Directory.Exists(target));
            RecoveryAssessment again = await engine.Recovery.AssessAsync(entry, null, Ct);
            Assert.IsType<RecoveryCompleted>(await engine.Recovery.ExecuteAsync(again, RecoveryChoice.PutOldBack, null, Ct));
        }
        else
        {
            Assert.Null(Assert.IsType<RecoveryCompleted>(finish).LeftoverPath);
            expected = new SortedDictionary<string, string?>(StringComparer.Ordinal);
            using ZipArchive zip = await ZipFile.OpenReadAsync(archive.FullPath, Ct);
            foreach (ZipArchiveEntry file in zip.Entries.Where(file => !RestoreArchiveInspector.IsInReservedArea(file.FullName)))
            {
                using StreamReader reader = new(await file.OpenAsync(Ct));
                expected[file.FullName] = await reader.ReadToEndAsync(Ct);
            }
        }

        Assert.Equal(expected, RestoreWorld.TreeOf(target));
        Assert.Empty((await engine.Journals.ListAsync(Ct)).Entries);
        Assert.DoesNotContain(
            Directory.EnumerateFileSystemEntries(Path.GetDirectoryName(target)!),
            path => path.Contains(".savegamebunker-restore-", StringComparison.Ordinal));
    }

    // The game id the list inside the v1-over-v2 fixtures names.
    private const string Listed = "fixture-game";

    // A v1 backup of changed saves in the game's archive folder under the name v1 gave it, and other saves on disk.
    private static async Task<(CatalogLoad Load, StoredArchive Archive)> StaleReadyAsync(RestoreWorld world)
    {
        CatalogLoad load = await world.Backup.LoadAsync(Listed);
        world.Backup.WriteSave("slot1.sav", "the saves on disk now", Listed);
        Directory.CreateDirectory(world.Backup.ArchiveFolder(Listed));
        string path = Path.Combine(world.Backup.ArchiveFolder(Listed), "2026-12-28_203846.zip");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Fixtures", "v1-over-v2", "changed-flat.zip"), path);
        return (load, world.ArchiveAt(world.Backup.Engine(), path, Listed));
    }

    // The call that moves the live folder aside, counted in a run of its own.
    private static async Task<int> MovedAsideIndexAsync()
    {
        using RestoreWorld dry = new();
        (CatalogLoad load, StoredArchive archive) = await StaleReadyAsync(dry);
        FaultInjectingFileOperations files = new(new PhysicalFileOperations(dry.Backup.Clock), FaultPlan.None);
        Assert.IsType<RestoreRestored>((await RestoreWorld.RestoreAsync(dry.Backup.Engine(files), load, archive)).Outcome);
        return files.CallLog.First(call => call.Member == nameof(IFileOperations.MoveDirectoryAsync)).Index;
    }

    private async Task AssertSilentAsync(SceneLayout layout, bool liveExistedBefore, bool safety, SilentAction action, bool targetRemains)
    {
        RecoveryScene scene = await _world.ArrangeAsync(layout, liveExistedBefore, safety);
        await AssertRunSilentAsync(scene, action, expectedRow: null, targetRemains: targetRemains);
    }

    private static async Task AssertRunSilentAsync(
        RecoveryScene scene,
        SilentAction action,
        RecoveryRow? expectedRow,
        RecoveryAssessment? known = null,
        bool targetRemains = true)
    {
        RecoveryAssessment assessment = known ?? await AssessAsync(scene);
        Assert.Equal(action, assessment.Decision.Silent);
        if (expectedRow is { } row)
        {
            Assert.Equal(row, assessment.Decision.Row);
        }

        RecoveryCompleted completed = Assert.IsType<RecoveryCompleted>(await scene.Engine.Recovery.ExecuteAsync(assessment, null, null, Ct));
        Assert.Null(completed.LeftoverPath);
        Assert.Empty(Siblings(scene));
        Assert.Empty(Journals(scene));
        Assert.Equal(targetRemains, Directory.Exists(scene.Plan.Target));
    }

    private async Task AssertNotVerifiedAsync(Func<RecoveryScene, Task> damage, SafetyArchiveState expected)
    {
        RecoveryScene scene = await _world.ArrangeAsync(new SceneLayout(true, true, false, false), true, true);
        await damage(scene);
        RecoveryAssessment assessment = await AssessAsync(scene);
        Assert.Equal(expected, assessment.Facts.Safety);
        Assert.Equal(AsideCoverage.NotChecked, assessment.Facts.Coverage);
        Assert.False(assessment.Decision.PreviousSavesAreSafe);
        Assert.Equal([RecoveryChoice.KeepFolders], assessment.Decision.Choices);
        Assert.True(Directory.Exists(scene.Plan.Old));
        Assert.Single(Journals(scene));
    }

    private async Task AssertKeepOnlyAsync(SceneLayout layout, RecoveryRow row)
    {
        RecoveryScene scene = await _world.ArrangeAsync(layout, true, true);
        RecoveryAssessment assessment = await AssessAsync(scene);
        Assert.Equal(row, assessment.Decision.Row);
        Assert.Null(assessment.Decision.Silent);
        Assert.Equal([RecoveryChoice.KeepFolders], assessment.Decision.Choices);
    }

    private async Task AssertFinishKeepsOldAsync(Func<RecoveryScene, Task> damage, bool parkRestore = false)
    {
        FaultInjectingFileOperations files = new(new PhysicalFileOperations(_world.Backup.Clock), FaultPlan.None);
        EngineServices engine = _world.Engine(files);
        RecoveryScene scene = await _world.ArrangeAsync(
            new SceneLayout(false, true, true, false),
            true,
            true,
            extractStaging: true,
            engine: engine,
            parkRestoreArchive: parkRestore);
        SortedDictionary<string, string?> oldBefore = RecoveryWorld.Tree(scene.Plan.Old);
        await damage(scene);
        RecoveryAssessment assessment = await engine.Recovery.AssessAsync(scene.Entry, null, Ct);
        Assert.Equal(
            [RecoveryChoice.FinishRestore, RecoveryChoice.PutOldBack, RecoveryChoice.KeepFolders],
            assessment.Decision.Choices);
        RecoveryCompleted completed = Assert.IsType<RecoveryCompleted>(
            await engine.Recovery.ExecuteAsync(assessment, RecoveryChoice.FinishRestore, null, Ct));
        Assert.Equal(scene.Plan.Old, completed.LeftoverPath);
        Assert.Equal(RecoveryWorld.NewFiles["slot.dat"], await File.ReadAllTextAsync(Path.Combine(scene.Plan.Target, "slot.dat"), Ct));
        Assert.Equal(oldBefore, RecoveryWorld.Tree(scene.Plan.Old));
        Assert.Empty(Journals(scene));
        Assert.DoesNotContain(
            files.CallLog,
            call => call.Member is nameof(IFileOperations.MoveDirectoryAsync) or nameof(IFileOperations.DeleteDirectoryAsync)
                && call.Paths.Any(path => Same(path, scene.Plan.Old)));
    }

    private static async Task<RecoveryAssessment> AssessAsync(RecoveryScene scene) =>
        await scene.Engine.Recovery.AssessAsync(scene.Entry, null, Ct);

    private static async Task<Manifest> ManifestOfAsync(RecoveryScene scene)
    {
        StoredArchive stored = scene.Engine.Archives.List(scene.Plan.BackupRoot, scene.Plan.Game).Archives
            .Single(archive => Same(archive.FullPath, scene.SafetyArchive!));
        return (await scene.Engine.Archives.ReadManifestAsync(stored, Ct)).Value!;
    }

    private static void RequireFileLock()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("platform: file-lock an exclusive handle blocks other opens only on Windows");
        }
    }

    private static bool Same(string? left, string? right) => WindowsPathComparer.Instance.Equals(left, right);

    private sealed class CancelOnReport(CancellationTokenSource source) : IProgress<long>
    {
        public void Report(long value) => source.Cancel();
    }

    private sealed class ListProgress(List<long> values) : IProgress<long>
    {
        public void Report(long value) => values.Add(value);
    }
}
