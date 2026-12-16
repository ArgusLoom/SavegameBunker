using SavegameBunker.Core.IO;
using SavegameBunker.Core.Restore;
using SavegameBunker.Core.Tests.Faults;

namespace SavegameBunker.Core.Tests.Restore;

/// <summary>
/// The crash sweep of the recovery actions (RST-11): every mutating call of every action, under every fault mode, lands
/// in another row of the table, and the next recovery settles it without losing a save.
/// </summary>
public sealed class RecoveryCrashSweepTests : IDisposable
{
    private readonly RecoveryWorld _world = new();

    // Retries on a transient lock wait on the real clock: nobody advances a fake one during a sweep.
    private readonly PhysicalFileOperations _real = new(TimeProvider.System);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _world.Dispose();

    /// <summary>A save the old folder holds and the safety archive does not.</summary>
    private enum LateWrite
    {
        None,
        NewFile,
        SameLengthAndTime,
    }

    private sealed record Case(string Name, RecoveryRow Row, RecoveryChoice? Choice)
    {
        public bool Live { get; init; }

        public bool Old { get; init; }

        public bool Staging { get; init; }

        public bool Trash { get; init; }

        public bool LiveExistedBefore { get; init; } = true;

        public SilentAction? Silent { get; init; }

        /// <summary>The safety archive is deleted before the action, so it may start with the trash as the only copy.</summary>
        public bool ArchiveRemoved { get; init; }

        public LateWrite Late { get; init; }
    }

    private static Case MidSwap(string name, RecoveryChoice choice) => new(name, RecoveryRow.MidSwap, choice) { Old = true, Staging = true };

    private static Case OldOnly(string name, RecoveryChoice choice) => new(name, RecoveryRow.OldOnly, choice) { Old = true };

    private static Case AfterSwapOld(string name, RecoveryChoice? choice) => new(name, RecoveryRow.OldLeftAfterSwap, choice) { Live = true, Old = true };

    private static Case AfterSwapTrash(string name, RecoveryChoice? choice) => new(name, RecoveryRow.TrashLeftAfterSwap, choice) { Live = true, Trash = true };

    private static Case StagingAlone(string name, RecoveryChoice? choice) => new(name, RecoveryRow.StagingAlone, choice) { Staging = true };

    private static Case Nothing(string name, RecoveryChoice? choice) => new(name, RecoveryRow.NothingFound, choice);

    private static Case TrashAlone(string name, RecoveryChoice choice) => new(name, RecoveryRow.TrashAlone, choice) { Trash = true };

    private static readonly Case[] Actions =
    [
        MidSwap("FinishRestore@R3 covered", RecoveryChoice.FinishRestore),
        MidSwap("FinishRestore@R3 not checked", RecoveryChoice.FinishRestore) with { ArchiveRemoved = true },
        MidSwap("PutOldBack@R3", RecoveryChoice.PutOldBack),
        MidSwap("PutOldBack@R3 no archive", RecoveryChoice.PutOldBack) with { ArchiveRemoved = true },
        MidSwap("KeepFolders@R3", RecoveryChoice.KeepFolders),
        MidSwap("KeepFolders@R3 no archive", RecoveryChoice.KeepFolders) with { ArchiveRemoved = true },
        OldOnly("PutOldBack@R4", RecoveryChoice.PutOldBack),
        OldOnly("KeepFolders@R4", RecoveryChoice.KeepFolders),
        AfterSwapOld("CleanLeftover@R5", null) with { Silent = SilentAction.CleanLeftover },
        AfterSwapOld("KeepFolders@R5 no archive", RecoveryChoice.KeepFolders) with { ArchiveRemoved = true },
        AfterSwapTrash("CleanLeftover@R6", null) with { Silent = SilentAction.CleanLeftover },
        AfterSwapTrash("KeepFolders@R6 no archive", RecoveryChoice.KeepFolders) with { ArchiveRemoved = true },
        StagingAlone("PutOldBack-safety@R8", RecoveryChoice.PutOldBack),
        StagingAlone("KeepFolders@R8", RecoveryChoice.KeepFolders),
        Nothing("PutOldBack-safety@R9", RecoveryChoice.PutOldBack),
        Nothing("KeepFolders@R9", RecoveryChoice.KeepFolders),
        TrashAlone("PutOldBack-safety@R10", RecoveryChoice.PutOldBack),
        TrashAlone("KeepFolders@R10", RecoveryChoice.KeepFolders),
        new("CleanStaging@R2", RecoveryRow.StagingBesideLive, null) { Live = true, Staging = true, Silent = SilentAction.CleanStaging },
        StagingAlone("CleanStaging@R8 no live before", null) with { LiveExistedBefore = false, Silent = SilentAction.CleanStaging },
        new("DiscardJournal@R1", RecoveryRow.JournalLeft, null) { Live = true, Silent = SilentAction.DiscardJournal },
        Nothing("DiscardJournal@R9 no live before", null) with { LiveExistedBefore = false, Silent = SilentAction.DiscardJournal },
        new("DeleteUnpublishedJournal@RT", RecoveryRow.JournalNotPublished, null) { Live = true, Silent = SilentAction.DeleteUnpublishedJournal },
    ];

    private static readonly Case[] LateWrites =
    [
        .. new[] { LateWrite.NewFile, LateWrite.SameLengthAndTime }.SelectMany(late => new[]
        {
            MidSwap($"{late} PutOldBack@R3", RecoveryChoice.PutOldBack) with { Late = late },
            MidSwap($"{late} KeepFolders@R3", RecoveryChoice.KeepFolders) with { Late = late },
            AfterSwapOld($"{late} KeepFolders@R5", RecoveryChoice.KeepFolders) with { Late = late },
        }),
    ];

    private static readonly FaultMode[] Modes = [FaultMode.FailBefore, FaultMode.CrashAfter, FaultMode.Tear, FaultMode.CancelAfter];

    public static TheoryData<string, FaultMode> ActionRows() => Rows(Actions);

    public static TheoryData<string, FaultMode> LateWriteRows() => Rows(LateWrites);

    private static TheoryData<string, FaultMode> Rows(Case[] cases)
    {
        TheoryData<string, FaultMode> rows = [];
        foreach (Case item in cases)
        {
            foreach (FaultMode mode in Modes)
            {
                rows.Add(item.Name, mode);
            }
        }

        return rows;
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-122")]
    public void The_sweep_holds_every_action_by_name()
    {
        Assert.Equal(
            [
                "CleanLeftover@R5",
                "CleanLeftover@R6",
                "CleanStaging@R2",
                "CleanStaging@R8 no live before",
                "DeleteUnpublishedJournal@RT",
                "DiscardJournal@R1",
                "DiscardJournal@R9 no live before",
                "FinishRestore@R3 covered",
                "FinishRestore@R3 not checked",
                "KeepFolders@R10",
                "KeepFolders@R3",
                "KeepFolders@R3 no archive",
                "KeepFolders@R4",
                "KeepFolders@R5 no archive",
                "KeepFolders@R6 no archive",
                "KeepFolders@R8",
                "KeepFolders@R9",
                "PutOldBack-safety@R10",
                "PutOldBack-safety@R8",
                "PutOldBack-safety@R9",
                "PutOldBack@R3",
                "PutOldBack@R3 no archive",
                "PutOldBack@R4",
            ],
            Actions.Select(item => item.Name).Order(StringComparer.Ordinal));
    }

    [Theory]
    [MemberData(nameof(ActionRows))]
    [Trait("Behavior", "BHV-RESTORE-122")]
    public Task Every_fault_of_a_recovery_action_lands_in_a_row_the_next_recovery_settles(string name, FaultMode mode) =>
        SweepAsync(Actions.Single(item => item.Name == name), mode);

    [Theory]
    [MemberData(nameof(LateWriteRows))]
    [Trait("Behavior", "BHV-RESTORE-129")]
    public Task A_save_the_safety_archive_lacks_survives_every_allowed_action_and_fault(string name, FaultMode mode) =>
        SweepAsync(LateWrites.Single(item => item.Name == name), mode);

    private string Root => _world.Backup.Combine();

    private async Task ArrangeAsync(Case item)
    {
        if (item.Row == RecoveryRow.JournalNotPublished)
        {
            RecoveryWorld.WriteTree(_world.SaveFolder, RecoveryWorld.OldFiles);
            await RecoveryWorld.WriteRefusedAsync(_world.Engine(), Guid.NewGuid().ToString("N") + ".json.tmp", "{");
            return;
        }

        // A restore never starts without the save folder's parent, so a scene with no folder at all still has one.
        Directory.CreateDirectory(Path.GetDirectoryName(_world.SaveFolder)!);

        // Beside an aside folder the save folder holds the restored saves; alone it still holds the previous ones.
        bool aside = item.Old || item.Trash;
        RecoveryScene scene = await _world.ArrangeAsync(
            new SceneLayout(item.Live, item.Old, item.Staging, item.Trash),
            item.LiveExistedBefore,
            safety: item.LiveExistedBefore,
            extractStaging: item.Row == RecoveryRow.MidSwap,
            liveFiles: aside ? RecoveryWorld.NewFiles : RecoveryWorld.OldFiles);
        if (item.ArchiveRemoved)
        {
            File.Delete(scene.SafetyArchive!);
        }

        if (item.Late == LateWrite.NewFile)
        {
            await File.WriteAllTextAsync(Path.Combine(scene.Plan.Old, "late.dat"), "late", Ct);
        }
        else if (item.Late == LateWrite.SameLengthAndTime)
        {
            string path = Path.Combine(scene.Plan.Old, "slot.dat");
            DateTime written = File.GetLastWriteTimeUtc(path);
            await File.WriteAllTextAsync(path, "OLD-SAVES", Ct);
            File.SetLastWriteTimeUtc(path, written);
        }
    }

    // The invariant of the sweep, checked right after the fault and again after every recovery that follows it.
    private async Task AssertNothingLostAsync(Case item, Dictionary<string, byte[]> archives)
    {
        Sweep.AssertUnchanged(archives);
        if (item.LiveExistedBefore)
        {
            SortedDictionary<string, string?> previous = new(RecoveryWorld.OldFiles.ToDictionary(pair => pair.Key, pair => (string?)pair.Value), StringComparer.Ordinal);
            Assert.True(
                await Sweep.HeldAsync(previous, _world.SaveFolder, _world.Backup.ArchiveFolder(), countTrash: item.ArchiveRemoved),
                "the previous saves are in neither the save folder, the old folder nor a verified archive");
        }

        if (item.Late != LateWrite.None)
        {
            (string file, string content) = item.Late == LateWrite.NewFile ? ("late.dat", "late") : ("slot.dat", "OLD-SAVES");
            string[] folders = [_world.SaveFolder, .. Sweep.Siblings(_world.SaveFolder, RestorePlan.OldMarker)];
            Assert.Contains(folders, folder =>
                File.Exists(Path.Combine(folder, file)) && File.ReadAllText(Path.Combine(folder, file)) == content);
        }
    }

    private async Task<RecoveryOutcome> ActAsync(Case item, IFileOperations files, CancellationToken ct)
    {
        EngineServices engine = _world.Engine(files);
        JournalEntry entry = Assert.Single((await engine.Recovery.ScanAsync(Ct)).Entries);
        RecoveryAssessment assessment = await engine.Recovery.AssessAsync(entry, null, Ct);
        Assert.Equal(item.Row, assessment.Decision.Row);
        Assert.Equal(item.Silent, assessment.Decision.Silent);
        return await engine.Recovery.ExecuteAsync(assessment, item.Choice, null, ct);
    }

    private async Task SweepAsync(Case item, FaultMode mode)
    {
        await ArrangeAsync(item);
        using WorldSnapshot snapshot = new(Root);
        Dictionary<string, byte[]> archives = Sweep.Archives(_world.Backup.BackupFolder);

        FaultInjectingFileOperations clean = new(_real, FaultPlan.None);
        Assert.IsType<RecoveryCompleted>(await ActAsync(item, clean, Ct));
        Assert.NotEmpty(clean.CallLog);
        await AssertNothingLostAsync(item, archives);
        int moveIn = clean.CallLog.FirstOrDefault(call => call.Member == nameof(IFileOperations.MoveDirectoryAsync))?.Index ?? 0;

        // The rows a crash of an action can leave; the live-recreated, old-and-trash and unobservable rows are not among them.
        string[] named =
        [
            "JournalLeft", "StagingBesideLive", "MidSwap", "OldOnly", "OldLeftAfterSwap", "TrashLeftAfterSwap",
            "StagingAlone", "NothingFound", "TrashAlone",
        ];
        List<CancellationTokenSource> sources = [];
        try
        {
            int total = await FaultHarness.ForEachCallIndexAsync(
                planFor: n =>
                {
                    snapshot.Restore();
                    sources.Add(new CancellationTokenSource());
                    return Sweep.Plan(mode, n, sources[^1]);
                },
                runOnce: async wrapper => await ActAsync(item, wrapper, sources[^1].Token),
                assertAfter: async (n, wrapper) =>
                {
                    await AssertNothingLostAsync(item, archives);

                    // Round 6: until the move-in, the trash or the save folder holds the saves without the archive's help.
                    if (item is { Row: RecoveryRow.TrashAlone, Choice: RecoveryChoice.PutOldBack } && wrapper.Triggered && n <= moveIn)
                    {
                        SortedDictionary<string, string?> previous = new(RecoveryWorld.OldFiles.ToDictionary(pair => pair.Key, pair => (string?)pair.Value), StringComparer.Ordinal);
                        Assert.True(await Sweep.HeldAsync(previous, _world.SaveFolder, archiveFolder: null, countTrash: true));
                    }

                    string? landing = await Sweep.RecoverAsync(Root, () => _world.Engine(_real), _ => AssertNothingLostAsync(item, archives));
                    if (landing is not null)
                    {
                        if (item.Row == RecoveryRow.JournalNotPublished)
                        {
                            Assert.Equal("JournalNotPublished (tmp)", landing);
                        }
                        else
                        {
                            Assert.Contains(landing, named);
                        }
                    }
                },
                _real,
                maxCalls: 20);
            Assert.Equal(clean.CallLog.Count, total);
        }
        finally
        {
            sources.ForEach(source => source.Dispose());
        }
    }
}
