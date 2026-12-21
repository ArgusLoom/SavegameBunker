using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Progress;
using SavegameBunker.Core.Restore;

namespace SavegameBunker.App.Tests.Harness;

/// <summary>Which of the four folders of an interrupted restore exist beside the save folder.</summary>
internal sealed record InterruptedLayout(bool Live, bool Old, bool Staging, bool Trash);

/// <summary>One interrupted restore built on disk by <see cref="InterruptedRestore"/>.</summary>
internal sealed record InterruptedScene(RestorePlan Plan, string? SafetyArchive, string? RestoreArchive);

/// <summary>
/// Puts an interrupted restore on disk in an <see cref="AppWorld"/>: a real journal published through the engine's own store, any mix
/// of the four folders, and real archives made by a real backup, so the recovery that runs over it is the shipped one. Only temp folders.
/// </summary>
internal static class InterruptedRestore
{
    /// <summary>The files the save folder holds before the restore, and the safety archive holds.</summary>
    public static readonly IReadOnlyDictionary<string, string> OldFiles = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["slot.dat"] = "old-saves",
        ["nested/keep.dat"] = "kept",
    };

    /// <summary>The files of the backup the restore was putting in place.</summary>
    public static readonly IReadOnlyDictionary<string, string> NewFiles = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["slot.dat"] = "new-saves",
    };

    /// <summary>The folder of the journals of this world.</summary>
    public static string JournalsFolder(this AppWorld world) => Path.Combine(world.Root, "localdata", "journals");

    /// <summary>Builds the scene for <paramref name="game"/>: a safety archive of <see cref="OldFiles"/>, a restore archive of <see cref="NewFiles"/> extracted into staging when asked, and the journal.</summary>
    public static async Task<InterruptedScene> ArrangeAsync(
        this AppWorld world,
        string game,
        InterruptedLayout layout,
        bool liveExistedBefore = true,
        bool safety = true,
        bool extractStaging = false,
        DateTime? createdUtc = null)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        CatalogLoad load = (await world.Engine.Catalog.OpenAsync(world.CatalogPath, ct)).Current;
        GameId id = GameId.Create(game)!;
        string save = world.SaveFolder(game);

        string? safetyArchive = null;
        if (safety)
        {
            Replace(save, OldFiles);
            safetyArchive = await BackUpAsync(world, load, id, ct);
        }

        string? restoreArchive = null;
        if (extractStaging)
        {
            // An archive is named to the second; the second backup waits for the next one.
            await Task.Delay(1100, ct);
            Replace(save, NewFiles);
            restoreArchive = await BackUpAsync(world, load, id, ct);
        }

        if (Directory.Exists(save))
        {
            Directory.Delete(save, recursive: true);
        }

        string restoreId = Guid.NewGuid().ToString("N");
        RestorePlan plan = RestorePlan.Create(
            restoreId,
            id,
            "Game " + game,
            createdUtc ?? DateTime.UtcNow,
            save,
            save,
            restoreArchive ?? safetyArchive ?? Path.Combine(world.BackupRoot, "none.zip"),
            DateTime.Now,
            safetyArchive,
            world.BackupRoot,
            liveExistedBefore);

        if (layout.Live)
        {
            Write(plan.Target, NewFiles);
        }

        if (layout.Old)
        {
            Write(plan.Old, OldFiles);
        }

        if (layout.Staging)
        {
            if (restoreArchive is null)
            {
                Write(plan.Staging, new Dictionary<string, string>(StringComparer.Ordinal) { ["partial.dat"] = "partial" });
            }
            else
            {
                var files = new PhysicalFileOperations(TimeProvider.System);
                ArchiveInspection inspection = await new RestoreArchiveInspector(files, TimeProvider.System).InspectAsync(restoreArchive, id, ct);
                await files.ExtractArchiveAsync(restoreArchive, plan.Staging, inspection.Plan!, null, ct);
            }
        }

        if (layout.Trash)
        {
            Write(plan.Trash, OldFiles);
        }

        await world.Engine.Journals.PublishAsync(plan, ct);
        return new InterruptedScene(plan, safetyArchive, restoreArchive);
    }

    /// <summary>Writes a file into the journals folder that the strict reader refuses, so the journal cannot be read.</summary>
    public static async Task WriteUnreadableJournalAsync(this AppWorld world, string name = "broken.json")
    {
        Directory.CreateDirectory(world.JournalsFolder());
        await File.WriteAllTextAsync(Path.Combine(world.JournalsFolder(), name), "{ this is not a journal", TestContext.Current.CancellationToken);
    }

    /// <summary>The files under <paramref name="folder"/> as relative path and content, or empty when it does not exist.</summary>
    public static SortedDictionary<string, string> Tree(string folder)
    {
        SortedDictionary<string, string> tree = new(StringComparer.Ordinal);
        if (Directory.Exists(folder))
        {
            foreach (string file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
            {
                tree[Path.GetRelativePath(folder, file).Replace('\\', '/')] = File.ReadAllText(file);
            }
        }

        return tree;
    }

    private static async Task<string> BackUpAsync(AppWorld world, CatalogLoad load, GameId id, CancellationToken ct)
    {
        EnsureBackupResult result = await world.Engine.Backup.EnsureBackupAsync(
            new EnsureBackupRequest(load, id, EnsureBackupOptions.ForBackupAnyway, new OperationId(1)),
            null,
            ct);
        return Assert.IsType<EnsureBackupCreated>(result).Archive.FullPath;
    }

    private static void Replace(string folder, IReadOnlyDictionary<string, string> files)
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }

        Write(folder, files);
    }

    private static void Write(string folder, IReadOnlyDictionary<string, string> files)
    {
        Directory.CreateDirectory(folder);
        foreach ((string relative, string content) in files)
        {
            string path = Path.Combine(folder, relative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content);
        }
    }
}
