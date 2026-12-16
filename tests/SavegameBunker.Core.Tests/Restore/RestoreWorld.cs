using SavegameBunker.Acceptance.World;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Progress;
using SavegameBunker.Core.Restore;
using SavegameBunker.Core.Tests.Backup;

namespace SavegameBunker.Core.Tests.Restore;

/// <summary>What one <see cref="RestoreWorld.RestoreAsync"/> call produced.</summary>
/// <param name="Outcome">The outcome.</param>
/// <param name="Prompts">Every question the engine asked, in order.</param>
/// <param name="Progress">Every report that reached the caller, in order.</param>
/// <param name="SwapBegins">How many times the engine called <c>onSwapBegin</c>.</param>
internal sealed record RestoreRun(
    RestoreOutcome Outcome,
    IReadOnlyList<RestorePrompt> Prompts,
    IReadOnlyList<OperationProgress> Progress,
    int SwapBegins)
{
    /// <summary>The phases in report order with consecutive repeats collapsed, which is the sequence of steps the user sees.</summary>
    public IReadOnlyList<OperationPhase> Steps
    {
        get
        {
            List<OperationPhase> steps = [];
            foreach (OperationProgress report in Progress)
            {
                if (steps.Count == 0 || steps[^1] != report.Phase)
                {
                    steps.Add(report.Phase);
                }
            }

            return steps;
        }
    }
}

/// <summary>
/// A scratch world for the restore engine tests: <see cref="BackupWorld"/> (a catalog, save folders, a backup root, a fake
/// clock), plus the steps every restore test repeats: back the saves up, find the archive, run the restore with a recording
/// question and progress. Every engine of the world has its own journals folder under the world's root.
/// </summary>
internal sealed class RestoreWorld : IDisposable
{
    public const string Game = BackupWorld.Game;

    public BackupWorld Backup { get; } = new();

    public string SaveFolder => Backup.SaveFolder();

    public string ArchiveFolder => Backup.ArchiveFolder();

    /// <summary>The journals folder every engine of this world uses (<c>LocalDataRoot/journals</c>).</summary>
    public string JournalsFolder => Backup.Combine("local", "journals");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => Backup.Dispose();

    /// <summary>Takes a backup of the saves as they are, then moves the clock on so the next archive gets a later name.</summary>
    public async Task<StoredArchive> BackUpAsync(CatalogLoad load, string id = Game)
    {
        EngineServices engine = Backup.Engine();
        EnsureBackupResult result = await BackupWorld.BackupAsync(engine, load, id, ct: Ct);
        BackupArchiveRef archive = Assert.IsType<EnsureBackupCreated>(result).Archive;
        Backup.Clock.Advance(TimeSpan.FromMinutes(1));
        return ArchiveAt(engine, archive.FullPath, id);
    }

    /// <summary>The listing's record of the archive file at <paramref name="path"/>.</summary>
    public StoredArchive ArchiveAt(EngineServices engine, string path, string id = Game) =>
        engine.Archives.List(Backup.BackupFolder, GameId.Create(id)!).Archives.Single(archive => archive.FullPath == path);

    /// <summary>Runs one restore through <see cref="EngineServices.Restore"/> with a recording question.</summary>
    /// <param name="engine">The engine; its file seam decides what the run can be made to suffer.</param>
    /// <param name="load">The loaded catalog.</param>
    /// <param name="archive">The archive to restore.</param>
    /// <param name="answer">The answer to the question.</param>
    /// <param name="whileAsking">Runs when the question is asked, before the answer is returned.</param>
    /// <param name="ct">The caller's token; the test token when omitted.</param>
    /// <param name="onSwapBegin">Called in addition to the counting callback, at the point of no return.</param>
    /// <param name="confirm">Replaces the yes/no answer when the test's question has to cancel or throw.</param>
    /// <param name="onReport">Runs for each progress report, on the calling thread, after it has been recorded.</param>
    public static async Task<RestoreRun> RestoreAsync(
        EngineServices engine,
        CatalogLoad load,
        StoredArchive archive,
        bool answer = true,
        Action<RestorePrompt>? whileAsking = null,
        CancellationToken? ct = null,
        Action? onSwapBegin = null,
        Func<RestorePrompt, CancellationToken, ValueTask<bool>>? confirm = null,
        Action<OperationProgress>? onReport = null)
    {
        List<RestorePrompt> prompts = [];
        RecordingProgress<OperationProgress> progress = new();
        IProgress<OperationProgress> sink = onReport is null ? progress : new ReportingProgress(progress, onReport);
        int swapBegins = 0;
        RestoreOutcome outcome = await engine.Restore.RestoreAsync(
            new RestoreRequest(load, archive.Game, archive, new OperationId(1)),
            (prompt, token) =>
            {
                prompts.Add(prompt);
                whileAsking?.Invoke(prompt);
                return confirm is null ? ValueTask.FromResult(answer) : confirm(prompt, token);
            },
            () =>
            {
                swapBegins++;
                onSwapBegin?.Invoke();
            },
            sink,
            ct ?? Ct);
        return new RestoreRun(outcome, prompts, progress.Values, swapBegins);
    }

    /// <summary>
    /// Every file below <paramref name="folder"/> as relative path to text, and every empty folder as <c>path/</c> to
    /// <c>null</c>, so two trees compare with one assertion.
    /// </summary>
    public static SortedDictionary<string, string?> TreeOf(string folder)
    {
        SortedDictionary<string, string?> tree = new(StringComparer.Ordinal);
        foreach (string path in Directory.EnumerateFileSystemEntries(folder, "*", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(folder, path).Replace('\\', '/');
            if (Directory.Exists(path))
            {
                if (!Directory.EnumerateFileSystemEntries(path).Any())
                {
                    tree[relative + "/"] = null;
                }
            }
            else
            {
                tree[relative] = File.ReadAllText(path);
            }
        }

        return tree;
    }

    /// <summary>The names of the sibling folders a restore leaves beside the save folder; none when it cleaned up.</summary>
    public string[] RestoreSiblings() =>
        [.. Directory.EnumerateFileSystemEntries(Path.GetDirectoryName(SaveFolder)!)
            .Select(path => Path.GetFileName(path))
            .Where(name => name.Contains(".savegamebunker-restore-", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)];

    /// <summary>The files in the journals folder; empty when the folder does not exist.</summary>
    public string[] JournalFiles() =>
        Directory.Exists(JournalsFolder) ? [.. Directory.EnumerateFiles(JournalsFolder).Order(StringComparer.Ordinal)] : [];

    /// <summary>The archives in the game's archive folder, as file names.</summary>
    public string[] ArchiveNames() =>
        Directory.Exists(ArchiveFolder)
            ? [.. Directory.EnumerateFiles(ArchiveFolder).Select(path => Path.GetFileName(path)).Order(StringComparer.Ordinal)]
            : [];

    /// <summary>Records a report and then runs the test's hook, so a cancel from the hook is visible to the next boundary.</summary>
    private sealed class ReportingProgress(RecordingProgress<OperationProgress> inner, Action<OperationProgress> then) : IProgress<OperationProgress>
    {
        public void Report(OperationProgress value)
        {
            inner.Report(value);
            then(value);
        }
    }
}
