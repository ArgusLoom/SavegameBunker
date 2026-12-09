using System.Text;
using System.Text.Json;

namespace SavegameBunker.Acceptance.World;

/// <summary>
/// One test's filesystem world: a <see cref="TempRoot"/> holding <c>saves/&lt;gameId&gt;</c> and a
/// <c>backups</c> folder, plus writers for files and catalogs. Catalog templates are written with
/// forward slashes, the form CLAUDE.md shows, because doubled backslashes are JSON's one real
/// hand-editing hazard.
/// </summary>
public sealed class TestWorld : IDisposable
{
    private TestWorld(TempRoot root)
    {
        Root = root;
        BackupRoot = root.Combine("backups");
        Directory.CreateDirectory(BackupRoot);
    }

    public TempRoot Root { get; }

    /// <summary>The <c>backups</c> folder, created empty.</summary>
    public string BackupRoot { get; }

    public static TestWorld Create() => new(TempRoot.Create());

    /// <summary>The save folder of <paramref name="gameId"/>, created on first use.</summary>
    public string SaveDir(string gameId)
    {
        var path = Root.Combine("saves", gameId);
        Directory.CreateDirectory(path);
        return path;
    }

    /// <summary>
    /// Writes <paramref name="content"/> (UTF-8, no BOM) to <paramref name="relativePath"/> under the
    /// root, creating parent folders. Pass <paramref name="lastWriteUtc"/> to fix the timestamp
    /// instead of sleeping between writes.
    /// </summary>
    public string WriteFile(string relativePath, string content, DateTime? lastWriteUtc = null)
    {
        var path = Root.Combine(relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content, new UTF8Encoding(false));
        if (lastWriteUtc is { } stamp)
            File.SetLastWriteTimeUtc(path, stamp);
        return path;
    }

    /// <summary>
    /// Writes <c>games.json</c> under the root and returns its path. <paramref name="backupRootTemplate"/>
    /// null leaves the key out; every template has backslashes turned into forward slashes.
    /// </summary>
    public string WriteCatalog(
        string? backupRootTemplate,
        params (string Id, string DisplayName, string SaveDirTemplate)[] games)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            if (backupRootTemplate is not null)
                writer.WriteString("backupRoot", Slashes(backupRootTemplate));
            writer.WriteStartArray("games");
            foreach (var (id, displayName, saveDirTemplate) in games)
            {
                writer.WriteStartObject();
                writer.WriteString("id", id);
                writer.WriteString("displayName", displayName);
                writer.WriteString("saveDirTemplate", Slashes(saveDirTemplate));
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return WriteRawCatalog(Encoding.UTF8.GetString(stream.ToArray()));
    }

    /// <summary>Writes <paramref name="json"/> verbatim as <c>games.json</c>, for malformed-catalog cases.</summary>
    public string WriteRawCatalog(string json)
    {
        var path = Root.Combine("games.json");
        File.WriteAllText(path, json, new UTF8Encoding(false));
        return path;
    }

    public void Dispose() => Root.Dispose();

    private static string Slashes(string template) => template.Replace('\\', '/');
}
