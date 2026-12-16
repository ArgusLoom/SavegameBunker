using System.Diagnostics;
using SavegameBunker.Core;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Progress;
using SavegameBunker.Core.Restore;
using SavegameBunker.Core.Tests.Faults;

namespace SavegameBunker.Drill;

/// <summary>
/// The fresh-process recovery drill (RST-11). Each command is one process; the only thing one hands to the next is the
/// disk below the world folder, which is what makes the drill a proof that recovery needs nothing from memory.
/// </summary>
/// <remarks>
/// <c>setup &lt;world&gt;</c>, <c>restore-crash &lt;world&gt; &lt;role&gt;</c>,
/// <c>recover-crash &lt;world&gt; &lt;choice&gt; &lt;role&gt;</c>, <c>assess &lt;world&gt;</c> and
/// <c>execute &lt;world&gt; &lt;choice|silent&gt;</c>. The roles are <c>publish</c>, <c>aside</c>, <c>move-in</c> and
/// <c>trash</c>. A crash command ends by killing its own process.
/// </remarks>
internal static class Program
{
    private const int Failed = 2;
    private const int RoleNotFound = 3;
    private const string CrashMessage = "drill: planned process death";

    // Setup runs an hour before everything else, so a safety copy is always newer than the archive.
    private const int SetupHour = 8;
    private const int LaterHour = 9;

    public static async Task<int> Main(string[] args)
    {
        DrillWorld world = new(args[1]);
        switch (args[0])
        {
            case "setup":
                await SetupAsync(world);
                return 0;
            case "restore-crash":
                return await RestoreCrashAsync(world, args[2]);
            case "recover-crash":
                return await RecoverCrashAsync(world, Enum.Parse<RecoveryChoice>(args[2]), args[3]);
            case "assess":
                await AssessAsync(world);
                return 0;
            case "execute":
                await ExecuteAsync(world, args[2] == "silent" ? null : Enum.Parse<RecoveryChoice>(args[2]));
                return 0;
            default:
                await Console.Error.WriteLineAsync($"drill: unknown command {args[0]}");
                return Failed;
        }
    }

    // Not Environment.FailFast: on Windows that raises an error report whose dialog holds the process until somebody
    // clicks it. Killing our own process is as abrupt (no finally block, no flush, a non-zero exit) and raises none.
    // The line on stderr is how the test tells the planned death from any other failure.
    private static void Die()
    {
        Console.Error.WriteLine(CrashMessage);
        using Process self = Process.GetCurrentProcess();
        self.Kill();
        Thread.Sleep(Timeout.Infinite);
    }

    private static FaultInjectingFileOperations Files(FaultPlan plan) => new(new PhysicalFileOperations(TimeProvider.System), plan);

    private static async Task SetupAsync(DrillWorld world)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(world.CatalogPath)!);
        await File.WriteAllTextAsync(world.CatalogPath, world.CatalogText());
        world.Save("slot.dat", "first");
        world.Save("nested/deep.dat", "deep");

        EngineServices engine = world.Engine(Files(FaultPlan.None), SetupHour);
        EnsureBackupResult backup = await engine.Backup.EnsureBackupAsync(
            new EnsureBackupRequest(
                (await engine.Catalog.OpenAsync(world.CatalogPath, CancellationToken.None)).Current,
                GameId.Create(DrillWorld.Game)!,
                EnsureBackupOptions.ForBackupAnyway,
                new OperationId(1)),
            null,
            CancellationToken.None);
        world.WriteState(new DrillState(((EnsureBackupCreated)backup).Archive.FullPath, null));

        // The saves the restore is about to replace.
        world.Save("slot.dat", "second");
        world.Save("added.dat", "added");
    }

    private static async Task RestoreAsync(DrillWorld world, IFileOperations files)
    {
        EngineServices engine = world.Engine(files, LaterHour);
        GameId game = GameId.Create(DrillWorld.Game)!;
        string archivePath = world.ReadState().Archive;
        StoredArchive archive = engine.Archives.List(world.BackupFolder, game).Archives.Single(candidate => candidate.FullPath == archivePath);
        RestoreOutcome outcome = await engine.Restore.RestoreAsync(
            new RestoreRequest((await engine.Catalog.OpenAsync(world.CatalogPath, CancellationToken.None)).Current, game, archive, new OperationId(2)),
            (_, _) => ValueTask.FromResult(true),
            null,
            null,
            CancellationToken.None);
        if (outcome is not RestoreRestored)
        {
            throw new InvalidOperationException($"drill: the restore did not finish: {outcome.GetType().Name}");
        }
    }

    private static async Task<int> RestoreCrashAsync(DrillWorld world, string role)
    {
        // The index comes from a dry run over a second world built by the same deterministic setup.
        DrillWorld dry = new(world.Root + "-dry");
        await SetupAsync(dry);
        FaultInjectingFileOperations log = Files(FaultPlan.None);
        await RestoreAsync(dry, log);
        Directory.Delete(dry.Root, recursive: true);
        if (RestoreCrashIndex(log.CallLog, role) is not { } index)
        {
            return await NotFoundAsync(role);
        }

        world.WriteState(world.ReadState() with { CrashRole = role });
        await RestoreAsync(world, Files(FaultPlan.RunAfter(index, Die)));
        await Console.Error.WriteLineAsync("drill: the planned crash did not happen");
        return Failed;
    }

    private static async Task<int> RecoverCrashAsync(DrillWorld world, RecoveryChoice choice, string role)
    {
        // The same setup and the same crash, simulated in this process, then the choice run to the end.
        DrillWorld dry = new(world.Root + "-dry");
        await SetupAsync(dry);
        FaultInjectingFileOperations log = Files(FaultPlan.None);
        await RestoreAsync(dry, log);
        Directory.Delete(dry.Root, recursive: true);
        if (RestoreCrashIndex(log.CallLog, world.ReadState().CrashRole!) is not { } crashIndex)
        {
            return await NotFoundAsync(role);
        }

        await SetupAsync(dry);
        try
        {
            await RestoreAsync(dry, Files(FaultPlan.CrashAfter(crashIndex)));
        }
        catch (SimulatedCrashException)
        {
            // The dry world is now what the real crash left in the real world.
        }

        FaultInjectingFileOperations recovery = Files(FaultPlan.None);
        await RecoverAsync(dry, recovery, choice);
        Directory.Delete(dry.Root, recursive: true);
        if (IndexOf(recovery.CallLog, role) is not { } index)
        {
            return await NotFoundAsync(role);
        }

        await RecoverAsync(world, Files(FaultPlan.RunAfter(index, Die)), choice);
        await Console.Error.WriteLineAsync("drill: the planned crash did not happen");
        return Failed;
    }

    private static async Task<int> NotFoundAsync(string role)
    {
        await Console.Error.WriteLineAsync($"drill: no call has the role {role}");
        return RoleNotFound;
    }

    // A restore that dies "at move-in" dies with the move still to do, right after the call before it, so both sibling
    // folders are there. Every other role, and every role of a recovery, dies right after its own call.
    private static int? RestoreCrashIndex(IReadOnlyList<CallLogEntry> log, string role) =>
        IndexOf(log, role) is { } index ? (role == "move-in" ? index - 1 : index) : null;

    private static int? IndexOf(IReadOnlyList<CallLogEntry> log, string role) =>
        log.FirstOrDefault(call => role switch
        {
            "publish" => call.Member == nameof(IFileOperations.PublishNewAsync) && call.Paths[1].EndsWith(".json", StringComparison.Ordinal),
            "aside" => IsMove(call) && call.Paths[1].Contains(RestorePlan.OldMarker, StringComparison.Ordinal),
            "move-in" => IsMove(call) && call.Paths[0].Contains(RestorePlan.StagingMarker, StringComparison.Ordinal),
            "trash" => IsMove(call) && call.Paths[1].Contains(RestorePlan.TrashMarker, StringComparison.Ordinal),
            _ => false,
        })?.Index;

    private static bool IsMove(CallLogEntry call) => call.Member == nameof(IFileOperations.MoveDirectoryAsync);

    private static async Task<(EngineServices Engine, RecoveryAssessment Assessment)> AssessOneAsync(DrillWorld world, IFileOperations files)
    {
        EngineServices engine = world.Engine(files, LaterHour);
        JournalEntry entry = (await engine.Recovery.ScanAsync(CancellationToken.None)).Entries.Single();
        return (engine, await engine.Recovery.AssessAsync(entry, null, CancellationToken.None));
    }

    private static async Task<RecoveryOutcome> RecoverAsync(DrillWorld world, IFileOperations files, RecoveryChoice? choice)
    {
        (EngineServices engine, RecoveryAssessment assessment) = await AssessOneAsync(world, files);
        return await engine.Recovery.ExecuteAsync(assessment, choice, null, CancellationToken.None);
    }

    private static DrillResult Describe(RecoveryAssessment assessment, string? outcome) => new(
        assessment.Decision.Row.ToString(),
        assessment.Decision.Silent?.ToString(),
        [.. assessment.Decision.Choices.Select(choice => choice.ToString())],
        assessment.Decision.PutOldBackFrom?.ToString(),
        assessment.Decision.PreviousSavesAreSafe,
        assessment.Facts.Safety.ToString(),
        assessment.OpenFolderPath,
        outcome);

    private static async Task AssessAsync(DrillWorld world)
    {
        (_, RecoveryAssessment assessment) = await AssessOneAsync(world, Files(FaultPlan.None));
        world.WriteResult(Describe(assessment, null));
    }

    private static async Task ExecuteAsync(DrillWorld world, RecoveryChoice? choice)
    {
        (EngineServices engine, RecoveryAssessment assessment) = await AssessOneAsync(world, Files(FaultPlan.None));
        RecoveryOutcome outcome = await engine.Recovery.ExecuteAsync(assessment, choice, null, CancellationToken.None);
        world.WriteResult(Describe(assessment, outcome.GetType().Name));
    }
}
