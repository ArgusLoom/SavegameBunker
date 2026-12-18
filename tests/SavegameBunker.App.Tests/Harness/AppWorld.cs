using SavegameBunker.App.Infrastructure;
using SavegameBunker.Core;
using SavegameBunker.Core.Logging;
using SavegameBunker.Core.Paths;
using SavegameBunker.Core.Settings;

namespace SavegameBunker.App.Tests.Harness;

/// <summary>
/// A throwaway machine for App tests: one temp folder holding a catalog file, save folders, a backup root
/// and the app's local data folder, and the real engine built over it through the same composition the app
/// uses. Nothing here touches the real <c>%LOCALAPPDATA%</c> or a real save folder.
/// </summary>
internal sealed class AppWorld : IDisposable
{
    private AppWorld(string root, AppServices services)
    {
        Root = root;
        Services = services;
        CatalogPath = Path.Combine(root, "games.json");
        BackupRoot = Path.Combine(root, "backups");
    }

    /// <summary>The temp folder everything lives in.</summary>
    public string Root { get; }

    /// <summary>The engine, the settings store and the log, built by the one composition over this world.</summary>
    public AppServices Services { get; }

    /// <summary>The real engine over this world.</summary>
    public EngineServices Engine => Services.Engine;

    /// <summary>The settings store over this world, never the real <c>%LOCALAPPDATA%</c> one.</summary>
    public SettingsStore Settings => Services.Settings;

    /// <summary>The file log over this world.</summary>
    public FileLog Log => Services.Log;

    /// <summary>Where <c>settings.json</c> is in this world.</summary>
    public string SettingsFile => Services.Settings.FilePath;

    /// <summary>The catalog file the world wrote.</summary>
    public string CatalogPath { get; }

    /// <summary>The backup folder the catalog names; it does not exist until the first backup.</summary>
    public string BackupRoot { get; }

    /// <summary>The save folder of the game with <paramref name="id"/>.</summary>
    public string SaveFolder(string id) => Path.Combine(Root, "saves", id);

    /// <summary>
    /// Creates the world with one game per entry of <paramref name="games"/> (id, display name), each with a save
    /// folder that holds one file, and a catalog that names the backup folder.
    /// </summary>
    public static AppWorld Create(params (string Id, string Name)[] games) => Build(withBackupFolder: true, games);

    /// <summary>
    /// Creates the world like <see cref="Create"/>, but the catalog names no backup folder yet, so the first backup has to ask for one.
    /// </summary>
    public static AppWorld CreateWithoutBackupFolder(params (string Id, string Name)[] games) => Build(withBackupFolder: false, games);

    /// <summary>
    /// Creates the world with no game and puts the catalog file <paramref name="fixture"/> of the Fixtures folder in place of the one the
    /// world wrote, byte for byte, so a test of a broken games list starts from a file it can compare afterwards.
    /// </summary>
    public static AppWorld CreateFromFixture(string fixture)
    {
        AppWorld world = Build(withBackupFolder: true, []);
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Fixtures", fixture), world.CatalogPath, overwrite: true);
        return world;
    }

    private static AppWorld Build(bool withBackupFolder, (string Id, string Name)[] games)
    {
        string root = Path.Combine(Path.GetTempPath(), "SavegameBunker.AppTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string profile = Path.Combine(root, "profile");
        var folders = new KnownFolderValues(
            Documents: Path.Combine(profile, "Documents"),
            SavedGames: Path.Combine(profile, "Saved Games"),
            AppData: Path.Combine(profile, "AppData", "Roaming"),
            LocalAppData: Path.Combine(profile, "AppData", "Local"),
            UserProfile: profile);
        var locations = new AppLocations(Path.Combine(root, "exe"), Path.Combine(root, "localdata"));
        var world = new AppWorld(root, AppComposition.CreateServices(folders, locations, TimeProvider.System, LogLevel.Info));

        var entries = new List<string>();
        foreach ((string id, string name) in games)
        {
            string save = world.SaveFolder(id);
            Directory.CreateDirectory(save);
            File.WriteAllText(Path.Combine(save, "slot1.sav"), "save data of " + id);
            entries.Add(
                $$"""{ "id": "{{id}}", "displayName": "{{name}}", "saveDirTemplate": "{{Forward(save)}}" }""");
        }

        string rootEntry = withBackupFolder ? "\"backupRoot\": \"" + Forward(world.BackupRoot) + "\", " : string.Empty;
        File.WriteAllText(world.CatalogPath, $$"""{ {{rootEntry}}"games": [ {{string.Join(", ", entries)}} ] }""");
        return world;
    }

    /// <summary>Deletes the temp folder.</summary>
    public void Dispose()
    {
        // The log writes behind the test, so its last entries land before the folder goes and none recreates it afterwards.
        Log.FlushAsync().GetAwaiter().GetResult();
        try
        {
            Directory.Delete(Root, recursive: true);
        }
        catch (IOException)
        {
            // A leftover temp folder is not a test failure.
        }
    }

    private static string Forward(string path) => path.Replace('\\', '/');
}
