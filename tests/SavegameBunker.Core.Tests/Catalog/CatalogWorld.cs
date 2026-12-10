using System.Text;
using Microsoft.Extensions.Time.Testing;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Layout;
using SavegameBunker.Core.Paths;
using SavegameBunker.Core.Tests.IO;

namespace SavegameBunker.Core.Tests.Catalog;

/// <summary>
/// A scratch world for the catalog tests: a temp folder holding a catalog folder, the save folders and
/// the backup root, plus the engine wired over it through <see cref="TestEngine"/>. It exists only so
/// the three catalog test classes build the same layout in one place.
/// </summary>
internal sealed class CatalogWorld : IDisposable
{
    private readonly TempFolder _temp = new();

    public CatalogWorld()
    {
        CatalogDirectory = _temp.Combine("catalog");
        Directory.CreateDirectory(CatalogDirectory);
        CatalogPath = Path.Combine(CatalogDirectory, "games.json");
        BackupFolder = _temp.Combine("backups");
        Folders = new KnownFolderValues(
            _temp.Combine("docs"),
            _temp.Combine("savedgames"),
            _temp.Combine("appdata"),
            _temp.Combine("localappdata"),
            _temp.Combine("profile"));
        Locations = new AppLocations(_temp.Combine("app"), _temp.Combine("local"));
    }

    /// <summary>The scratch root.</summary>
    public string Root => _temp.Root;

    /// <summary>The folder the catalog lives in.</summary>
    public string CatalogDirectory { get; }

    /// <summary>The default catalog path, <c>games.json</c> in <see cref="CatalogDirectory"/>.</summary>
    public string CatalogPath { get; }

    /// <summary>The backup folder the standard catalog names; it is never created.</summary>
    public string BackupFolder { get; }

    /// <summary>The Known Folders every engine of this world sees.</summary>
    public KnownFolderValues Folders { get; }

    /// <summary>The program and data locations every engine of this world sees.</summary>
    public AppLocations Locations { get; }

    /// <summary>Builds an engine over this world, with real file operations and a fake clock unless given.</summary>
    public EngineServices Engine(
        IFileOperations? files = null,
        TimeProvider? clock = null,
        IPathCanonicalizer? canonicalizer = null)
    {
        var time = clock ?? new FakeTimeProvider();
        return TestEngine.Create(Folders, files, time, Locations, canonicalizer);
    }

    /// <summary>A path below the scratch root.</summary>
    public string Combine(params string[] parts) => _temp.Combine(parts);

    /// <summary>The path in the forward-slash form the catalog file uses.</summary>
    public static string Slash(string path) => path.Replace('\\', '/');

    /// <summary>The save folder of the standard catalog's game <paramref name="id"/>.</summary>
    public string SaveFolder(string id) => _temp.Combine("saves", id);

    /// <summary>
    /// A catalog text with a leading comment, so a rewrite by the app is visible in the bytes, a backup
    /// folder beside the world and one game per <paramref name="ids"/> entry. Entry <c>n</c> starts on
    /// line <c>4 + n</c>.
    /// </summary>
    public string Standard(params string[] ids)
    {
        var entries = string.Join(
            "\n",
            ids.Select(id => $$"""    { "id": "{{id}}", "displayName": "{{id}}", "saveDirTemplate": "{{Slash(SaveFolder(id))}}" },"""));
        return $$"""
            // hand-edited note
            {
              "backupRoot": "{{Slash(BackupFolder)}}",
              "games": [
            {{entries}}
              ]
            }
            """;
    }

    /// <summary>Writes <paramref name="text"/> as the catalog, UTF-8 without a byte order mark.</summary>
    public Task WriteAsync(string text, CancellationToken cancellationToken) =>
        File.WriteAllTextAsync(CatalogPath, text, new UTF8Encoding(false), cancellationToken);

    /// <summary>The bytes of the catalog on disk.</summary>
    public Task<byte[]> ReadAsync(CancellationToken cancellationToken) => File.ReadAllBytesAsync(CatalogPath, cancellationToken);

    /// <summary>The names of the files in the catalog folder, ordered, so a stray temp or safety copy shows.</summary>
    public string[] CatalogFolderFiles() =>
        [.. Directory.EnumerateFileSystemEntries(CatalogDirectory).Select(Path.GetFileName).Order(StringComparer.Ordinal)!];

    /// <summary>
    /// Advances <paramref name="clock"/> past the resolve time limit until <paramref name="task"/> completes.
    /// A single advance could land before the code under test has registered its timer, so the test
    /// repeats it; the real deadline only bounds a hung test.
    /// </summary>
    public static async Task AdvanceUntilCompletedAsync(FakeTimeProvider clock, Task task, CancellationToken cancellationToken)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (!task.IsCompleted)
        {
            Assert.True(DateTime.UtcNow < deadline, "the task did not complete after the clock passed the time limit");
            clock.Advance(LayoutChecker.ResolveTimeLimit + TimeSpan.FromSeconds(1));
            await Task.Delay(10, cancellationToken);
        }
    }

    public void Dispose() => _temp.Dispose();
}
