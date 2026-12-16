using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Restore;
using SavegameBunker.Core.Tests.Backup;

namespace SavegameBunker.Core.Tests.Restore;

/// <summary>The folders a <see cref="RecoveryWorld"/> scene puts beside the save folder.</summary>
internal sealed record SceneLayout(bool Live, bool Old, bool Staging, bool Trash);

/// <summary>One interrupted restore built on disk: a real journal, and the archives the rows that need proof were given.</summary>
internal sealed record RecoveryScene(
    EngineServices Engine,
    CatalogLoad Load,
    RestorePlan Plan,
    JournalEntry Entry,
    string? SafetyArchive,
    string? RestoreArchive);

/// <summary>
/// A scratch world for recovery tests. It writes a valid journal through <see cref="JournalStore.PublishAsync"/> and any mix
/// of the four folders, plus an optional safety archive and restore archive made by a real backup. It does not use
/// <see cref="RestoreWorld"/>, which plan 05-07 edits in the same wave.
/// </summary>
internal sealed class RecoveryWorld : IDisposable
{
    public const string Game = BackupWorld.Game;

    public static readonly IReadOnlyDictionary<string, string> OldFiles = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["slot.dat"] = "old-saves",
        ["nested/keep.dat"] = "kept",
    };

    public static readonly IReadOnlyDictionary<string, string> NewFiles = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["slot.dat"] = "new-saves",
    };

    public BackupWorld Backup { get; } = new();

    public string SaveFolder => Backup.SaveFolder();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => Backup.Dispose();

    public EngineServices Engine(IFileOperations? files = null) => Backup.Engine(files);

    /// <summary>
    /// Row R3 with a verified safety archive of the old folder and a staging folder extracted from a second archive,
    /// so finishing the restore can re-check both.
    /// </summary>
    public Task<RecoveryScene> MidSwapAsync(EngineServices? engine = null) =>
        ArrangeAsync(new SceneLayout(false, true, true, false), liveExistedBefore: true, safety: true, extractStaging: true, engine: engine);

    /// <summary>
    /// Publishes one journal and builds the folders the row needs. <paramref name="safety"/> backs up
    /// <see cref="OldFiles"/> first. <paramref name="extractStaging"/> backs up <see cref="NewFiles"/> and extracts that
    /// archive into the staging folder, so the staging check passes.
    /// </summary>
    public async Task<RecoveryScene> ArrangeAsync(
        SceneLayout layout,
        bool liveExistedBefore,
        bool safety,
        bool extractStaging = false,
        EngineServices? engine = null,
        string? safetyArchive = null,
        IReadOnlyDictionary<string, string>? oldFiles = null,
        IReadOnlyDictionary<string, string>? liveFiles = null,
        IReadOnlyDictionary<string, string>? trashFiles = null,
        IReadOnlyDictionary<string, string>? looseStaging = null,
        bool asTmp = false,
        string game = Game,
        IReadOnlyDictionary<string, string>? safetyFiles = null,
        bool parkRestoreArchive = false)
    {
        EngineServices built = engine ?? Engine();
        if (Directory.Exists(built.Journals.Folder))
        {
            foreach (string file in Directory.EnumerateFiles(built.Journals.Folder))
            {
                File.Delete(file);
            }
        }

        string? parent = Path.GetDirectoryName(SaveFolder);
        if (!string.IsNullOrEmpty(parent) && Directory.Exists(parent))
        {
            string leaf = Path.GetFileName(SaveFolder);
            foreach (string sibling in Directory.EnumerateDirectories(parent))
            {
                string name = Path.GetFileName(sibling);
                if (name.StartsWith(leaf + ".savegamebunker-restore-", StringComparison.OrdinalIgnoreCase))
                {
                    Directory.Delete(sibling, recursive: true);
                }
            }
        }

        CatalogLoad load = await Backup.LoadAsync(game);
        GameId id = GameId.Create(game)!;
        string? restoreArchive = null;

        IReadOnlyDictionary<string, string> saved = safetyFiles ?? OldFiles;
        if (safety && safetyArchive is null)
        {
            safetyArchive = await BackupContentAsync(built, load, game, saved);
        }

        if (extractStaging)
        {
            restoreArchive = await BackupContentAsync(built, load, game, NewFiles);
            if (parkRestoreArchive)
            {
                string parked = Backup.Combine("parked-restore.zip");
                File.Copy(restoreArchive, parked, overwrite: true);
                restoreArchive = parked;
            }
        }

        if (safetyArchive is not null && !liveExistedBefore)
        {
            throw new InvalidOperationException("A safety archive is refused unless the save folder existed before the restore.");
        }

        if (Directory.Exists(SaveFolder))
        {
            Directory.Delete(SaveFolder, recursive: true);
        }

        string restoreId = Guid.NewGuid().ToString("N");
        string target = SaveFolder;
        string archivePath = restoreArchive ?? safetyArchive ?? Path.Combine(Backup.BackupFolder, "none.zip");
        RestorePlan plan = RestorePlan.Create(
            restoreId,
            id,
            game,
            Backup.Clock.GetUtcNow().UtcDateTime,
            target,
            target,
            archivePath,
            Backup.Clock.GetUtcNow().UtcDateTime,
            safetyArchive,
            Backup.BackupFolder,
            liveExistedBefore);

        if (layout.Live)
        {
            WriteTree(plan.Target, liveFiles ?? NewFiles);
        }

        if (layout.Old)
        {
            WriteTree(plan.Old, oldFiles ?? saved);
        }

        if (layout.Staging)
        {
            if (extractStaging)
            {
                await ExtractAsync(Backup.Clock, restoreArchive!, plan.Staging, id, Ct);
            }
            else
            {
                WriteTree(plan.Staging, looseStaging ?? new Dictionary<string, string>(StringComparer.Ordinal) { ["partial.dat"] = "partial" });
            }
        }

        if (layout.Trash)
        {
            WriteTree(plan.Trash, trashFiles ?? saved);
        }

        string published = await built.Journals.PublishAsync(plan, Ct);
        if (asTmp)
        {
            File.Move(published, Path.Combine(built.Journals.Folder, restoreId + ".json.tmp"));
        }

        JournalEntry entry = (await built.Journals.ListAsync(Ct)).Entries.Single(candidate =>
            candidate.Plan?.RestoreId == restoreId || candidate.Path.Contains(restoreId, StringComparison.Ordinal));
        return new RecoveryScene(built, load, plan, entry, safetyArchive, restoreArchive);
    }

    /// <summary>A second valid journal for the same target, so listing marks both conflicting.</summary>
    public static async Task<JournalEntry> PublishConflictAsync(RecoveryScene scene)
    {
        string restoreId = Guid.NewGuid().ToString("N");
        RestorePlan plan = RestorePlan.Create(
            restoreId,
            scene.Plan.Game,
            scene.Plan.DisplayName,
            scene.Plan.CreatedUtc,
            scene.Plan.SaveFolder,
            scene.Plan.Target,
            scene.Plan.ArchivePath,
            scene.Plan.ArchiveTakenAt,
            scene.Plan.SafetyArchivePath,
            scene.Plan.BackupRoot,
            scene.Plan.LiveExistedBefore);
        await scene.Engine.Journals.PublishAsync(plan, Ct);
        return (await scene.Engine.Journals.ListAsync(Ct)).Entries.Single(entry => entry.Plan?.RestoreId == restoreId);
    }

    /// <summary>Writes a journal file the strict reader refuses, and returns the listing's entry for it.</summary>
    public static async Task<JournalEntry> WriteRefusedAsync(EngineServices engine, string name, string text)
    {
        Directory.CreateDirectory(engine.Journals.Folder);
        string path = Path.Combine(engine.Journals.Folder, name);
        await File.WriteAllTextAsync(path, text, Ct);
        return (await engine.Journals.ListAsync(Ct)).Entries.Single(entry => entry.Path == path);
    }

    public async Task<string> BackupContentAsync(
        EngineServices engine,
        CatalogLoad load,
        string game,
        IReadOnlyDictionary<string, string> files)
    {
        if (Directory.Exists(Backup.SaveFolder(game)))
        {
            Directory.Delete(Backup.SaveFolder(game), recursive: true);
        }

        WriteTree(Backup.SaveFolder(game), files);
        EnsureBackupCreated created = Assert.IsType<EnsureBackupCreated>(await BackupWorld.BackupAsync(engine, load, game, ct: Ct));
        Backup.Clock.Advance(TimeSpan.FromMinutes(1));
        return created.Archive.FullPath;
    }

    public static async Task ExtractAsync(TimeProvider clock, string archive, string destination, GameId game, CancellationToken ct)
    {
        PhysicalFileOperations files = new(clock);
        RestoreArchiveInspector inspector = new(files, clock);
        ArchiveInspection inspection = await inspector.InspectAsync(archive, game, ct);
        Assert.Equal(InspectionVerdict.Usable, inspection.Verdict);
        await files.ExtractArchiveAsync(archive, destination, inspection.Plan!, null, ct);
    }

    public static void WriteTree(string root, IReadOnlyDictionary<string, string> files)
    {
        Directory.CreateDirectory(root);
        foreach ((string relative, string content) in files)
        {
            string path = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content);
        }
    }

    public static SortedDictionary<string, string?> Tree(string folder) =>
        Directory.Exists(folder) ? RestoreWorld.TreeOf(folder) : [];
}
